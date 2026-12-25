using System.Globalization;
using System.Text.RegularExpressions;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Dtos;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Batch;

public sealed partial class InterestCalculationJob(
    TransactionDbContext db,
    TimeProvider timeProvider,
    ILogger<InterestCalculationJob> logger)
{
    public const string DefaultDisclosureGroupId = "DEFAULT";
    public const string InterestTypeCd = "01";
    public const int InterestCatCd = 5;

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

    // Legacy CBACT04C 1300-COMPUTE-INTEREST: (TRAN-CAT-BAL * DIS-INT-RATE) / 1200 with exact 2-decimal rounding.
    public static decimal CalculateMonthlyInterest(decimal balance, decimal annualRate) =>
        Math.Round((balance * annualRate) / 1200m, 2, MidpointRounding.AwayFromZero);

    public async Task<InterestCalculationResult> RunAsync(string period, CancellationToken ct = default)
    {
        if (!TryParsePeriod(period, out var year, out var month))
        {
            throw new ArgumentException("'period' must be in YYYY-MM format (e.g. 2026-12).", nameof(period));
        }

        var normalizedPeriod = $"{year:D4}-{month:D2}";

        var existingRun = await db.BatchJobRuns.AsNoTracking()
            .FirstOrDefaultAsync(r => r.JobName == BatchJobNames.IntCalc && r.RunKey == normalizedPeriod, ct);

        if (existingRun is not null && existingRun.Status == BatchRunStatus.Completed)
        {
            logger.LogInformation(
                "Skipping INTCALC for period {Period}; already completed in batch run {BatchRunId}.",
                normalizedPeriod,
                existingRun.Id);

            return new InterestCalculationResult(
                existingRun.Id,
                normalizedPeriod,
                existingRun.ProcessedCount,
                TotalInterestAmount: 0m,
                Skipped: true,
                existingRun.Status);
        }

        var startedAt = timeProvider.GetUtcNow();
        var batchRunId = Guid.NewGuid();
        var isRelational = db.Database.IsRelational();

        await using var dbTransaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var eligibleBalances = await db.TranCatBalances.AsNoTracking()
            .Where(b => b.Balance > 0 && !(b.TypeCd == InterestTypeCd && b.CatCd == InterestCatCd))
            .OrderBy(b => b.AcctId)
            .ThenBy(b => b.TypeCd)
            .ThenBy(b => b.CatCd)
            .ToListAsync(ct);

        var accounts = await db.AccountProjections.AsNoTracking()
            .ToDictionaryAsync(a => a.AcctId, ct);

        var cardsByAcct = (await db.CardProjections.AsNoTracking()
                .OrderBy(c => c.CardNum)
                .ToListAsync(ct))
            .GroupBy(c => c.AcctId)
            .ToDictionary(g => g.Key, g => g.First());

        var disclosureRates = (await db.DisclosureGroups.AsNoTracking()
                .ToListAsync(ct))
            .ToDictionary(
                g => (g.AcctGroupId.Trim(), g.TypeCd.Trim(), g.CatCd),
                g => g.InterestRate);

        var periodEndDate = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var periodEndUtc = new DateTimeOffset(periodEndDate.ToDateTime(new TimeOnly(23, 59, 59)), TimeSpan.Zero);
        var now = timeProvider.GetUtcNow();

        var sequence = 0;
        var totalInterest = 0m;
        var interestByAcct = new Dictionary<long, decimal>();

        foreach (var bal in eligibleBalances)
        {
            if (!accounts.TryGetValue(bal.AcctId, out var account) ||
                char.ToUpperInvariant(account.Status) != 'Y')
            {
                continue;
            }

            if (!cardsByAcct.TryGetValue(bal.AcctId, out var card))
            {
                logger.LogWarning(
                    "Skipping INTCALC for account {AcctId}; no card found in card_projection.",
                    bal.AcctId);
                continue;
            }

            var typeCd = bal.TypeCd.Trim();
            var rate = ResolveInterestRate(account.GroupId, typeCd, bal.CatCd, disclosureRates);
            if (rate <= 0m)
            {
                continue;
            }

            var monthlyInt = CalculateMonthlyInterest(bal.Balance, rate);
            if (monthlyInt <= 0m)
            {
                continue;
            }

            sequence++;
            var tranId = $"INT{year:D4}{month:D2}{sequence:D7}";

            var interestTran = new Entities.Transaction
            {
                TranId = tranId,
                TypeCd = InterestTypeCd,
                CatCd = InterestCatCd,
                Source = "System",
                Description = $"Int. for a/c {bal.AcctId}",
                Amt = monthlyInt,
                MerchantId = 0,
                MerchantName = null,
                MerchantCity = null,
                MerchantZip = null,
                CardNum = card.CardNum.Trim(),
                OrigTs = periodEndUtc,
                ProcTs = now
            };

            db.Transactions.Add(interestTran);
            db.EnqueueOutbox(TransactionResponse.ToPostedEvent(interestTran, bal.AcctId));

            interestByAcct[bal.AcctId] = interestByAcct.TryGetValue(bal.AcctId, out var accTotal)
                ? TransactionValidator.RoundMoney(accTotal + monthlyInt)
                : monthlyInt;
            totalInterest = TransactionValidator.RoundMoney(totalInterest + monthlyInt);
        }

        foreach (var (acctId, acctInterest) in interestByAcct)
        {
            await UpsertTranCatBalAsync(acctId, InterestTypeCd, InterestCatCd, acctInterest, isRelational, ct);
        }

        var completedAt = timeProvider.GetUtcNow();
        db.BatchJobRuns.Add(new BatchJobRun
        {
            Id = batchRunId,
            JobName = BatchJobNames.IntCalc,
            RunKey = normalizedPeriod,
            Status = BatchRunStatus.Completed,
            ProcessedCount = sequence,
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
            "Completed INTCALC for period {Period}: transactions={TranCount}, totalInterest={TotalInterest}.",
            normalizedPeriod,
            sequence,
            totalInterest);

        return new InterestCalculationResult(
            batchRunId,
            normalizedPeriod,
            sequence,
            totalInterest,
            Skipped: false,
            BatchRunStatus.Completed);
    }

    public static decimal ResolveInterestRate(
        string? accountGroupId,
        string typeCd,
        int catCd,
        IReadOnlyDictionary<(string GroupId, string TypeCd, int CatCd), decimal> rates)
    {
        var normalizedType = typeCd.Trim();
        var normalizedGroup = string.IsNullOrWhiteSpace(accountGroupId)
            ? DefaultDisclosureGroupId
            : accountGroupId.Trim();

        if (rates.TryGetValue((normalizedGroup, normalizedType, catCd), out var rate))
        {
            return rate;
        }

        if (!string.Equals(normalizedGroup, DefaultDisclosureGroupId, StringComparison.Ordinal) &&
            rates.TryGetValue((DefaultDisclosureGroupId, normalizedType, catCd), out var defaultRate))
        {
            return defaultRate;
        }

        return 0m;
    }

    private async Task UpsertTranCatBalAsync(
        long acctId,
        string typeCd,
        int catCd,
        decimal amount,
        bool isRelational,
        CancellationToken ct)
    {
        if (isRelational)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO tran_cat_bal (acct_id, type_cd, cat_cd, balance)
                VALUES ({acctId}, {typeCd}, {catCd}, {amount})
                ON CONFLICT (acct_id, type_cd, cat_cd)
                DO UPDATE SET balance = ROUND(tran_cat_bal.balance + EXCLUDED.balance, 2)
                """,
                ct);
            return;
        }

        var existing = await db.TranCatBalances.FindAsync([acctId, typeCd, catCd], ct);

        if (existing is null)
        {
            db.TranCatBalances.Add(new TranCatBal
            {
                AcctId = acctId,
                TypeCd = typeCd,
                CatCd = catCd,
                Balance = amount
            });
        }
        else
        {
            existing.Balance = TransactionValidator.RoundMoney(existing.Balance + amount);
        }
    }

    [GeneratedRegex(@"^\d{4}-\d{2}$")]
    private static partial Regex PeriodRegex();
}
