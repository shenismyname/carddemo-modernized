using System.Globalization;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Dtos;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Batch;

public static class PostingRejectionReasons
{
    public const int InvalidCardNumber = 100;
    public const string InvalidCardNumberDesc = "INVALID CARD NUMBER FOUND";

    public const int AccountNotFound = 101;
    public const string AccountNotFoundDesc = "ACCOUNT RECORD NOT FOUND";

    public const int OverlimitTransaction = 102;
    public const string OverlimitTransactionDesc = "OVERLIMIT TRANSACTION";

    public const int AccountExpired = 103;
    public const string AccountExpiredDesc = "TRANSACTION RECEIVED AFTER ACCT EXPIRATION";

    public const int AccountNotActive = 104;
    public const string AccountNotActiveDesc = "ACCOUNT IS NOT ACTIVE";

    public const int InvalidTranTypeOrCategory = 105;
    public const string InvalidTranTypeOrCategoryDesc = "INVALID TRANSACTION TYPE OR CATEGORY";

    public const int DuplicateTransactionId = 106;
    public const string DuplicateTransactionIdDesc = "DUPLICATE TRANSACTION ID";
}

public sealed class DailyPostingJob(
    TransactionDbContext db,
    TimeProvider timeProvider,
    ILogger<DailyPostingJob> logger)
{
    public async Task<DailyPostingResult> RunAsync(DateOnly runDate, CancellationToken ct = default)
    {
        var runKey = runDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var existingRun = await db.BatchJobRuns.AsNoTracking()
            .FirstOrDefaultAsync(r => r.JobName == BatchJobNames.PostTran && r.RunKey == runKey, ct);

        if (existingRun is not null &&
            existingRun.Status is BatchRunStatus.Completed or BatchRunStatus.CompletedWithRejects)
        {
            logger.LogInformation(
                "Skipping POSTTRAN for {RunDate}; already completed in batch run {BatchRunId}.",
                runKey,
                existingRun.Id);

            return new DailyPostingResult(
                existingRun.Id,
                runDate,
                existingRun.ProcessedCount,
                existingRun.RejectedCount,
                Skipped: true,
                existingRun.Status);
        }

        var startedAt = timeProvider.GetUtcNow();
        var batchRunId = Guid.NewGuid();
        var isRelational = db.Database.IsRelational();

        await using var dbTransaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var pendingItems = await db.PendingBatchTransactions
            .Where(p => p.RunDate == runDate && p.Status == PendingTransactionStatus.Pending)
            .OrderBy(p => p.OrigTs)
            .ThenBy(p => p.TranId)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);

        var cards = await db.CardProjections.AsNoTracking()
            .ToDictionaryAsync(c => c.CardNum.Trim(), StringComparer.Ordinal, ct);

        var accounts = await db.AccountProjections.AsNoTracking()
            .ToDictionaryAsync(a => a.AcctId, ct);

        var validCategories = (await db.TranCategories.AsNoTracking()
                .Select(c => new { c.TypeCd, c.CatCd })
                .ToListAsync(ct))
            .Select(c => (c.TypeCd.Trim(), c.CatCd))
            .ToHashSet();

        var candidateTranIds = pendingItems
            .Where(p => !string.IsNullOrWhiteSpace(p.TranId))
            .Select(p => p.TranId!.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var existingTranIds = candidateTranIds.Count == 0
            ? new HashSet<string>(StringComparer.Ordinal)
            : (await db.Transactions.AsNoTracking()
                .Where(t => candidateTranIds.Contains(t.TranId))
                .Select(t => t.TranId)
                .ToListAsync(ct))
            .Select(id => id.Trim())
            .ToHashSet(StringComparer.Ordinal);

        var runningBalances = accounts.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.CurrBal);
        var acceptedCount = 0;
        var rejectedCount = 0;
        var now = timeProvider.GetUtcNow();

        foreach (var item in pendingItems)
        {
            var cardNum = item.CardNum.Trim();
            var typeCd = TransactionValidator.NormalizeTypeCd(item.TypeCd);
            var amount = TransactionValidator.RoundMoney(item.Amt);
            var requestedTranId = string.IsNullOrWhiteSpace(item.TranId) ? null : item.TranId.Trim();

            var (reasonCode, reasonDesc, card) = ValidateItem(
                cardNum,
                typeCd,
                item.CatCd,
                amount,
                requestedTranId,
                cards,
                accounts,
                validCategories,
                existingTranIds,
                runningBalances);

            if (reasonCode != 0 || card is null)
            {
                db.RejectedTransactions.Add(new RejectedTransaction
                {
                    Id = Guid.NewGuid(),
                    BatchRunId = batchRunId,
                    RunDate = runDate,
                    TranId = requestedTranId,
                    CardNum = cardNum,
                    TypeCd = typeCd,
                    CatCd = item.CatCd,
                    Amt = amount,
                    OrigTs = item.OrigTs.ToUniversalTime(),
                    ReasonCode = reasonCode,
                    ReasonDescription = reasonDesc,
                    RejectedAt = now
                });

                item.Status = PendingTransactionStatus.Rejected;
                item.ProcessedAt = now;
                rejectedCount++;
                continue;
            }

            string tranId;
            if (requestedTranId is not null)
            {
                tranId = requestedTranId;
            }
            else
            {
                do
                {
                    tranId = await db.NextTransactionIdAsync(ct);
                } while (existingTranIds.Contains(tranId));
            }
            existingTranIds.Add(tranId);

            var posted = new Entities.Transaction
            {
                TranId = tranId,
                TypeCd = typeCd,
                CatCd = item.CatCd,
                Source = string.IsNullOrWhiteSpace(item.Source) ? "Batch" : item.Source.Trim(),
                Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(),
                Amt = amount,
                MerchantId = item.MerchantId,
                MerchantName = string.IsNullOrWhiteSpace(item.MerchantName) ? null : item.MerchantName.Trim(),
                MerchantCity = string.IsNullOrWhiteSpace(item.MerchantCity) ? null : item.MerchantCity.Trim(),
                MerchantZip = string.IsNullOrWhiteSpace(item.MerchantZip) ? null : item.MerchantZip.Trim(),
                CardNum = cardNum,
                OrigTs = item.OrigTs.ToUniversalTime(),
                ProcTs = now
            };

            db.Transactions.Add(posted);
            await UpsertTranCatBalAsync(card.AcctId, typeCd, item.CatCd, amount, isRelational, ct);

            runningBalances[card.AcctId] = TransactionValidator.RoundMoney(runningBalances[card.AcctId] + amount);
            item.TranId = tranId;
            item.Status = PendingTransactionStatus.Posted;
            item.ProcessedAt = now;

            db.EnqueueOutbox(TransactionResponse.ToPostedEvent(posted, card.AcctId));
            acceptedCount++;
        }

        var completedAt = timeProvider.GetUtcNow();
        var status = rejectedCount > 0 ? BatchRunStatus.CompletedWithRejects : BatchRunStatus.Completed;

        db.BatchJobRuns.Add(new BatchJobRun
        {
            Id = batchRunId,
            JobName = BatchJobNames.PostTran,
            RunKey = runKey,
            Status = status,
            ProcessedCount = acceptedCount,
            RejectedCount = rejectedCount,
            StartedAt = startedAt,
            CompletedAt = completedAt
        });

        db.EnqueueOutbox(new BatchPostingCompleted(runDate, acceptedCount, rejectedCount));

        await db.SaveChangesAsync(ct);

        if (dbTransaction is not null)
        {
            await dbTransaction.CommitAsync(ct);
        }

        logger.LogInformation(
            "Completed POSTTRAN for {RunDate}: accepted={AcceptedCount}, rejected={RejectedCount}.",
            runKey,
            acceptedCount,
            rejectedCount);

        return new DailyPostingResult(
            batchRunId,
            runDate,
            acceptedCount,
            rejectedCount,
            Skipped: false,
            status);
    }

    private static (int ReasonCode, string ReasonDesc, CardProjection? Card) ValidateItem(
        string cardNum,
        string typeCd,
        int catCd,
        decimal amount,
        string? requestedTranId,
        Dictionary<string, CardProjection> cards,
        Dictionary<long, AccountProjection> accounts,
        HashSet<(string TypeCd, int CatCd)> validCategories,
        HashSet<string> existingTranIds,
        Dictionary<long, decimal> runningBalances)
    {
        if (!cards.TryGetValue(cardNum, out var card))
        {
            return (PostingRejectionReasons.InvalidCardNumber, PostingRejectionReasons.InvalidCardNumberDesc, null);
        }

        if (!accounts.TryGetValue(card.AcctId, out var account))
        {
            return (PostingRejectionReasons.AccountNotFound, PostingRejectionReasons.AccountNotFoundDesc, null);
        }

        if (char.ToUpperInvariant(account.Status) != 'Y')
        {
            return (PostingRejectionReasons.AccountNotActive, PostingRejectionReasons.AccountNotActiveDesc, null);
        }

        var currentProjectedBal = runningBalances[card.AcctId];
        var nextProjectedBal = TransactionValidator.RoundMoney(currentProjectedBal + amount);
        if (amount > 0 && nextProjectedBal > account.CreditLimit)
        {
            return (PostingRejectionReasons.OverlimitTransaction, PostingRejectionReasons.OverlimitTransactionDesc, null);
        }

        if (!validCategories.Contains((typeCd, catCd)))
        {
            return (PostingRejectionReasons.InvalidTranTypeOrCategory, PostingRejectionReasons.InvalidTranTypeOrCategoryDesc, null);
        }

        if (requestedTranId is not null && existingTranIds.Contains(requestedTranId))
        {
            return (PostingRejectionReasons.DuplicateTransactionId, PostingRejectionReasons.DuplicateTransactionIdDesc, null);
        }

        return (0, string.Empty, card);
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
}
