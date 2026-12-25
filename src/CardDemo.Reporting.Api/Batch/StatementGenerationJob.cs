using System.Globalization;
using System.Text.RegularExpressions;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Batch;

public sealed record StatementGenerationResult(
    Guid? BatchRunId,
    string Period,
    int StatementCount,
    bool Skipped,
    string Status);

public sealed partial class StatementGenerationJob(
    ReportingDbContext db,
    TimeProvider timeProvider,
    ILogger<StatementGenerationJob> logger)
{
    public static bool TryParsePeriod(string period, out int year, out int month)
    {
        year = 0;
        month = 0;

        if (string.IsNullOrWhiteSpace(period))
        {
            return false;
        }

        var trimmed = period.Trim();
        if (!PeriodRegex().IsMatch(trimmed))
        {
            return false;
        }

        if (!DateOnly.TryParseExact(
                $"{trimmed}-01",
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var firstDay))
        {
            return false;
        }

        year = firstDay.Year;
        month = firstDay.Month;
        return true;
    }

    public async Task<StatementGenerationResult> RunAsync(string period, CancellationToken ct = default)
    {
        if (!TryParsePeriod(period, out var year, out var month))
        {
            throw new ArgumentException("'period' must be in YYYY-MM format (e.g. 2026-12).", nameof(period));
        }

        var normalizedPeriod = $"{year:D4}-{month:D2}";

        var existingRun = await db.BatchJobRuns.AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.JobName == ReportingBatchJobNames.StatementGeneration && r.RunKey == normalizedPeriod,
                ct);

        if (existingRun is not null && existingRun.Status == ReportingBatchRunStatus.Completed)
        {
            logger.LogInformation(
                "Skipping CBSTM03A statement generation for period {Period}; already completed in batch run {BatchRunId}.",
                normalizedPeriod,
                existingRun.Id);

            return new StatementGenerationResult(
                existingRun.Id,
                normalizedPeriod,
                existingRun.ProcessedCount,
                Skipped: true,
                existingRun.Status);
        }

        var startedAt = timeProvider.GetUtcNow();
        var batchRunId = Guid.NewGuid();
        var isRelational = db.Database.IsRelational();

        await using var dbTransaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var periodStart = new DateOnly(year, month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var periodStartUtc = new DateTimeOffset(periodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var nextPeriodStartUtc = new DateTimeOffset(periodStart.AddMonths(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var accounts = await db.DimAccounts.AsNoTracking()
            .Where(a => a.ActiveStatus == 'Y' || a.ActiveStatus == 'y')
            .OrderBy(a => a.AcctId)
            .ToListAsync(ct);

        var accountIds = accounts.Select(a => a.AcctId).ToList();

        var existingStatementAccts = accountIds.Count == 0
            ? new HashSet<long>()
            : (await db.Statements.AsNoTracking()
                .Where(s => s.Period == normalizedPeriod && accountIds.Contains(s.AcctId))
                .Select(s => s.AcctId)
                .ToListAsync(ct))
            .ToHashSet();

        var cards = accountIds.Count == 0
            ? new List<DimCard>()
            : await db.DimCards.AsNoTracking()
                .Where(c => accountIds.Contains(c.AcctId))
                .OrderBy(c => c.CardNum)
                .ToListAsync(ct);

        var cardsByAcct = cards
            .GroupBy(c => c.AcctId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var periodTransactions = accountIds.Count == 0
            ? new List<FactTransaction>()
            : await db.FactTransactions.AsNoTracking()
                .Where(t => accountIds.Contains(t.AcctId) &&
                            t.OrigTs >= periodStartUtc &&
                            t.OrigTs < nextPeriodStartUtc)
                .OrderBy(t => t.CardNum)
                .ThenBy(t => t.TranId)
                .ToListAsync(ct);

        var txByAcct = periodTransactions
            .GroupBy(t => t.AcctId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var custIds = cards
            .Where(c => c.CustId.HasValue)
            .Select(c => c.CustId!.Value)
            .Concat(periodTransactions.Where(t => t.CustId.HasValue).Select(t => t.CustId!.Value))
            .Distinct()
            .ToList();

        var customersById = custIds.Count == 0
            ? new Dictionary<long, DimCustomer>()
            : await db.DimCustomers.AsNoTracking()
                .Where(c => custIds.Contains(c.CustId))
                .ToDictionaryAsync(c => c.CustId, ct);

        var generatedAt = timeProvider.GetUtcNow();
        var generatedCount = 0;

        foreach (var account in accounts)
        {
            if (existingStatementAccts.Contains(account.AcctId))
            {
                continue;
            }

            txByAcct.TryGetValue(account.AcctId, out var acctTxs);
            acctTxs ??= [];

            DimCustomer? customer = null;
            if (cardsByAcct.TryGetValue(account.AcctId, out var acctCards))
            {
                var cardCustId = acctCards.FirstOrDefault(c => c.CustId.HasValue)?.CustId;
                if (cardCustId.HasValue)
                {
                    customersById.TryGetValue(cardCustId.Value, out customer);
                }
            }

            if (customer is null)
            {
                var txCustId = acctTxs.FirstOrDefault(t => t.CustId.HasValue)?.CustId;
                if (txCustId.HasValue)
                {
                    customersById.TryGetValue(txCustId.Value, out customer);
                }
            }

            var totalDebits = Math.Round(acctTxs.Where(t => t.Amt > 0).Sum(t => t.Amt), 2, MidpointRounding.AwayFromZero);
            var totalCredits = Math.Round(acctTxs.Where(t => t.Amt < 0).Sum(t => Math.Abs(t.Amt)), 2, MidpointRounding.AwayFromZero);
            var closingBal = Math.Round(account.CurrBal, 2, MidpointRounding.AwayFromZero);
            var openingBal = Math.Round(closingBal - totalDebits + totalCredits, 2, MidpointRounding.AwayFromZero);

            var (plainText, html) = StatementFormatter.Format(account, customer, acctTxs);

            var statementId = Guid.NewGuid();
            var statementUrl = $"/api/statements/{statementId}";

            db.Statements.Add(new Statement
            {
                StatementId = statementId,
                AcctId = account.AcctId,
                Period = normalizedPeriod,
                PeriodStart = periodStart,
                PeriodEnd = periodEnd,
                OpeningBal = openingBal,
                ClosingBal = closingBal,
                TotalDebits = totalDebits,
                TotalCredits = totalCredits,
                TranCount = acctTxs.Count,
                StatementUrl = statementUrl,
                PlainTextContent = plainText,
                HtmlContent = html,
                GeneratedAt = generatedAt
            });

            db.EnqueueOutbox(new BatchStatementGenerated(account.AcctId, normalizedPeriod, statementUrl));
            generatedCount++;
        }

        var completedAt = timeProvider.GetUtcNow();
        db.BatchJobRuns.Add(new BatchJobRun
        {
            Id = batchRunId,
            JobName = ReportingBatchJobNames.StatementGeneration,
            RunKey = normalizedPeriod,
            Status = ReportingBatchRunStatus.Completed,
            ProcessedCount = generatedCount,
            RejectedCount = 0,
            StartedAt = startedAt,
            CompletedAt = completedAt
        });

        await db.SaveChangesAsync(ct);

        if (dbTransaction is not null)
        {
            await dbTransaction.CommitAsync(ct);
        }

        logger.LogInformation(
            "Completed CBSTM03A statement generation for period {Period}: statements={StatementCount}.",
            normalizedPeriod,
            generatedCount);

        return new StatementGenerationResult(
            batchRunId,
            normalizedPeriod,
            generatedCount,
            Skipped: false,
            ReportingBatchRunStatus.Completed);
    }

    [GeneratedRegex(@"^\d{4}-\d{2}$")]
    private static partial Regex PeriodRegex();
}
