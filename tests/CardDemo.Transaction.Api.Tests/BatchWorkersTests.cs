using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Batch;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Endpoints;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CardDemo.Transaction.Api.Tests;

public sealed class BatchWorkersTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static async Task<TransactionDbContext> CreateSeededDbAsync()
    {
        var options = new DbContextOptionsBuilder<TransactionDbContext>()
            .UseInMemoryDatabase($"txn-batch-tests-{Guid.NewGuid():N}")
            .Options;

        var db = new TransactionDbContext(options);
        await TransactionDbInitializer.SeedReferenceDataAsync(db);
        return db;
    }

    private static void SeedProjections(
        TransactionDbContext db,
        long acctId,
        string cardNum,
        char status,
        decimal currBal,
        decimal creditLimit,
        string? groupId)
    {
        db.CardProjections.Add(CardProjection.FromEvent(new CardXrefUpserted(cardNum, acctId + 100, acctId)));
        db.AccountProjections.Add(AccountProjection.FromEvent(
            new AccountUpserted(acctId, status, currBal, creditLimit, groupId)));
    }

    [Fact]
    public async Task PostTran_AcceptsValidTransactions_RejectsInvalidWithoutAborting_UpdatesTranCatBal_AndEnqueuesOutbox()
    {
        await using var db = await CreateSeededDbAsync();
        var runDate = new DateOnly(2026, 12, 20);
        var origTs = new DateTimeOffset(2026, 12, 20, 14, 30, 0, TimeSpan.Zero);

        // Active account with $500 balance and $1000 credit limit ($500 available)
        SeedProjections(db, 10000000001L, "4000111122223333", 'Y', 500.00m, 1000.00m, "A000000000");
        // Inactive account
        SeedProjections(db, 10000000002L, "4000111122224444", 'N', 0.00m, 1000.00m, "DEFAULT");
        // Card with no matching account projection
        db.CardProjections.Add(CardProjection.FromEvent(new CardXrefUpserted("4000111122225555", 999L, 99999999999L)));

        // Existing transaction to test duplicate tran_id rejection
        db.Transactions.Add(new Entities.Transaction
        {
            TranId = "EXISTING00000001",
            TypeCd = "01",
            CatCd = 1,
            Source = "Online",
            Description = "Prior",
            Amt = 10.00m,
            CardNum = "4000111122223333",
            OrigTs = origTs.AddDays(-1),
            ProcTs = origTs.AddDays(-1)
        });

        db.PendingBatchTransactions.AddRange(
            // Valid #1: $200 purchase (running bal -> $700 <= $1000)
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "POST202612200001",
                TypeCd = "01",
                CatCd = 1,
                Source = "POS",
                Description = "Grocery Store",
                Amt = 200.00m,
                MerchantId = 1001,
                MerchantName = "FRESH MART",
                MerchantCity = "SEATTLE",
                MerchantZip = "98109",
                CardNum = "4000111122223333",
                OrigTs = origTs
            },
            // Valid #2: $150 purchase same category (running bal -> $850 <= $1000)
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "POST202612200002",
                TypeCd = "01",
                CatCd = 1,
                Source = "POS",
                Description = "Pharmacy",
                Amt = 150.00m,
                CardNum = "4000111122223333",
                OrigTs = origTs.AddMinutes(1)
            },
            // Invalid #1 (102): Overlimit ($850 + $200 = $1050 > $1000)
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "POST202612200003",
                TypeCd = "01",
                CatCd = 1,
                Source = "POS",
                Description = "Electronics",
                Amt = 200.00m,
                CardNum = "4000111122223333",
                OrigTs = origTs.AddMinutes(2)
            },
            // Invalid #2 (100): Card not found
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "POST202612200004",
                TypeCd = "01",
                CatCd = 1,
                Amt = 25.00m,
                CardNum = "4000999999999999",
                OrigTs = origTs.AddMinutes(3)
            },
            // Invalid #3 (101): Account not found
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "POST202612200005",
                TypeCd = "01",
                CatCd = 1,
                Amt = 25.00m,
                CardNum = "4000111122225555",
                OrigTs = origTs.AddMinutes(4)
            },
            // Invalid #4 (104): Account inactive
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "POST202612200006",
                TypeCd = "01",
                CatCd = 1,
                Amt = 25.00m,
                CardNum = "4000111122224444",
                OrigTs = origTs.AddMinutes(5)
            },
            // Invalid #5 (105): Invalid type/cat
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "POST202612200007",
                TypeCd = "99",
                CatCd = 99,
                Amt = 10.00m,
                CardNum = "4000111122223333",
                OrigTs = origTs.AddMinutes(6)
            },
            // Invalid #6 (106): Duplicate tran_id
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = "EXISTING00000001",
                TypeCd = "01",
                CatCd = 1,
                Amt = 10.00m,
                CardNum = "4000111122223333",
                OrigTs = origTs.AddMinutes(7)
            });

        await db.SaveChangesAsync();

        var job = new DailyPostingJob(db, TimeProvider.System, NullLogger<DailyPostingJob>.Instance);
        var result = await job.RunAsync(runDate);

        Assert.False(result.Skipped);
        Assert.Equal(2, result.TranCount);
        Assert.Equal(6, result.RejectedCount);
        Assert.Equal(BatchRunStatus.CompletedWithRejects, result.Status);

        // Verify posted transactions (1 pre-existing + 2 newly posted)
        var postedIds = await db.Transactions.OrderBy(t => t.TranId).Select(t => t.TranId).ToListAsync();
        Assert.Equal(["EXISTING00000001", "POST202612200001", "POST202612200002"], postedIds);

        // Verify tran_cat_bal accumulated $200 + $150 = $350
        var catBal = await db.TranCatBalances.SingleAsync(
            b => b.AcctId == 10000000001L && b.TypeCd == "01" && b.CatCd == 1);
        Assert.Equal(350.00m, catBal.Balance);

        // Verify rejected rows and reason codes
        var rejects = await db.RejectedTransactions.OrderBy(r => r.ReasonCode).ToListAsync();
        Assert.Equal(6, rejects.Count);
        Assert.Equal(
            [
                PostingRejectionReasons.InvalidCardNumber,
                PostingRejectionReasons.AccountNotFound,
                PostingRejectionReasons.OverlimitTransaction,
                PostingRejectionReasons.AccountNotActive,
                PostingRejectionReasons.InvalidTranTypeOrCategory,
                PostingRejectionReasons.DuplicateTransactionId
            ],
            rejects.Select(r => r.ReasonCode).ToArray());

        // Verify outbox messages: 2 transaction.posted + 1 batch.posting.completed
        var outbox = await db.OutboxMessages.ToListAsync();
        var postedEvents = outbox.Where(m => m.EventType == "transaction.posted").ToList();
        Assert.Equal(2, postedEvents.Count);

        var postedPayloads = postedEvents
            .Select(m => JsonSerializer.Deserialize<TransactionPosted>(m.Payload, JsonOptions)!)
            .OrderBy(p => p.TranId)
            .ToList();
        var firstPostedPayload = postedPayloads[0];
        Assert.Equal("POST202612200001", firstPostedPayload.TranId);
        Assert.Equal("01", firstPostedPayload.TypeCd);
        Assert.Equal(1, firstPostedPayload.CatCd);
        Assert.Equal(200.00m, firstPostedPayload.Amt);
        Assert.Equal("4000111122223333", firstPostedPayload.CardNum);
        Assert.Equal(10000000001L, firstPostedPayload.AcctId);
        Assert.Equal("FRESH MART", firstPostedPayload.MerchantName);

        var batchCompletedMsg = Assert.Single(outbox, m => m.EventType == "batch.posting.completed");
        var batchCompletedPayload = JsonSerializer.Deserialize<BatchPostingCompleted>(batchCompletedMsg.Payload, JsonOptions);
        Assert.NotNull(batchCompletedPayload);
        Assert.Equal(runDate, batchCompletedPayload.RunDate);
        Assert.Equal(2, batchCompletedPayload.TranCount);
        Assert.Equal(6, batchCompletedPayload.RejectedCount);
    }

    [Fact]
    public async Task PostTran_IsIdempotentOnRerun_ProducesNoDuplicateRecordsOrEvents()
    {
        await using var db = await CreateSeededDbAsync();
        var runDate = new DateOnly(2026, 12, 21);

        SeedProjections(db, 10000000001L, "4000111122223333", 'Y', 0.00m, 5000.00m, "DEFAULT");
        db.PendingBatchTransactions.Add(new PendingBatchTransaction
        {
            Id = Guid.NewGuid(),
            RunDate = runDate,
            TranId = "POST202612210001",
            TypeCd = "01",
            CatCd = 1,
            Amt = 100.00m,
            CardNum = "4000111122223333",
            OrigTs = new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero)
        });
        await db.SaveChangesAsync();

        var job = new DailyPostingJob(db, TimeProvider.System, NullLogger<DailyPostingJob>.Instance);
        var first = await job.RunAsync(runDate);
        var second = await job.RunAsync(runDate);

        Assert.False(first.Skipped);
        Assert.True(second.Skipped);
        Assert.Equal(first.BatchRunId, second.BatchRunId);
        Assert.Equal(1, await db.Transactions.CountAsync());
        Assert.Equal(100.00m, (await db.TranCatBalances.SingleAsync()).Balance);
        Assert.Equal(2, await db.OutboxMessages.CountAsync()); // 1 transaction.posted + 1 batch.posting.completed
        Assert.Equal(1, await db.BatchJobRuns.CountAsync());
    }

    [Theory]
    [InlineData(1000.00, 15.00, 12.50)]
    [InlineData(333.33, 25.00, 6.94)]
    [InlineData(100.00, 15.00, 1.25)]
    [InlineData(250.55, 25.00, 5.22)]
    public void CalculateMonthlyInterest_MatchesLegacyCbact04cFormulaWithExactDecimalRounding(
        decimal balance,
        decimal annualRate,
        decimal expected)
    {
        Assert.Equal(expected, InterestCalculationJob.CalculateMonthlyInterest(balance, annualRate));
    }

    [Fact]
    public async Task IntCalc_ResolvesDisclosureGroupWithDefaultFallback_CreatesInterestTxns_UpdatesTranCatBal_AndEnqueuesOutbox()
    {
        await using var db = await CreateSeededDbAsync();

        // Account 1: A000000000 group (01/1 = 15%, 01/2 = 25%)
        SeedProjections(db, 10000000001L, "4000111122220001", 'Y', 1333.33m, 5000.00m, "A000000000");
        // Account 2: Unknown group -> falls back to DEFAULT (01/1 = 15%)
        SeedProjections(db, 10000000002L, "4000111122220002", 'Y', 400.00m, 5000.00m, "CUSTOMGRP");
        // Account 3: ZEROAPR group -> 0% rate -> no interest
        SeedProjections(db, 10000000003L, "4000111122220003", 'Y', 800.00m, 5000.00m, "ZEROAPR");
        // Account 4: Inactive -> skipped
        SeedProjections(db, 10000000004L, "4000111122220004", 'N', 500.00m, 5000.00m, "DEFAULT");

        db.TranCatBalances.AddRange(
            new TranCatBal { AcctId = 10000000001L, TypeCd = "01", CatCd = 1, Balance = 1000.00m }, // 12.50
            new TranCatBal { AcctId = 10000000001L, TypeCd = "01", CatCd = 2, Balance = 333.33m },  // 6.94
            new TranCatBal { AcctId = 10000000001L, TypeCd = "01", CatCd = 5, Balance = 50.00m },   // prior interest -> skipped
            new TranCatBal { AcctId = 10000000001L, TypeCd = "02", CatCd = 1, Balance = -200.00m }, // negative -> skipped
            new TranCatBal { AcctId = 10000000002L, TypeCd = "01", CatCd = 1, Balance = 400.00m },  // 5.00 via DEFAULT fallback
            new TranCatBal { AcctId = 10000000003L, TypeCd = "01", CatCd = 1, Balance = 800.00m },  // 0.00 via ZEROAPR
            new TranCatBal { AcctId = 10000000004L, TypeCd = "01", CatCd = 1, Balance = 500.00m }); // inactive -> skipped

        await db.SaveChangesAsync();

        var job = new InterestCalculationJob(db, TimeProvider.System, NullLogger<InterestCalculationJob>.Instance);
        var result = await job.RunAsync("2026-12");

        Assert.False(result.Skipped);
        Assert.Equal("2026-12", result.Period);
        Assert.Equal(3, result.InterestTranCount);
        Assert.Equal(24.44m, result.TotalInterestAmount); // 12.50 + 6.94 + 5.00

        var interestTxns = await db.Transactions.OrderBy(t => t.TranId).ToListAsync();
        Assert.Equal(3, interestTxns.Count);
        Assert.All(interestTxns, tx =>
        {
            Assert.Equal("01", tx.TypeCd);
            Assert.Equal(5, tx.CatCd);
            Assert.Equal("System", tx.Source);
            Assert.StartsWith("Int. for a/c ", tx.Description);
        });
        Assert.Equal([12.50m, 6.94m, 5.00m], interestTxns.Select(t => t.Amt).ToArray());

        // Verify tran_cat_bal (01, 5) updated: acct 1 had 50.00 + 12.50 + 6.94 = 69.44; acct 2 created with 5.00
        var acct1IntBal = await db.TranCatBalances.SingleAsync(
            b => b.AcctId == 10000000001L && b.TypeCd == "01" && b.CatCd == 5);
        Assert.Equal(69.44m, acct1IntBal.Balance);

        var acct2IntBal = await db.TranCatBalances.SingleAsync(
            b => b.AcctId == 10000000002L && b.TypeCd == "01" && b.CatCd == 5);
        Assert.Equal(5.00m, acct2IntBal.Balance);

        // Verify 3 transaction.posted outbox messages
        var outbox = await db.OutboxMessages.Where(m => m.EventType == "transaction.posted").ToListAsync();
        Assert.Equal(3, outbox.Count);
        var payloads = outbox.Select(m => JsonSerializer.Deserialize<TransactionPosted>(m.Payload, JsonOptions)!).ToList();
        Assert.All(payloads, p =>
        {
            Assert.Equal("01", p.TypeCd);
            Assert.Equal(5, p.CatCd);
        });
        Assert.Equal(24.44m, payloads.Sum(p => p.Amt));
    }

    [Fact]
    public async Task IntCalc_IsIdempotentOnRerun_ProducesNoDuplicateTransactionsOrEvents()
    {
        await using var db = await CreateSeededDbAsync();
        SeedProjections(db, 10000000001L, "4000111122220001", 'Y', 1000.00m, 5000.00m, "DEFAULT");
        db.TranCatBalances.Add(new TranCatBal { AcctId = 10000000001L, TypeCd = "01", CatCd = 1, Balance = 1000.00m });
        await db.SaveChangesAsync();

        var job = new InterestCalculationJob(db, TimeProvider.System, NullLogger<InterestCalculationJob>.Instance);
        var first = await job.RunAsync("2026-12");
        var second = await job.RunAsync("2026-12");

        Assert.False(first.Skipped);
        Assert.True(second.Skipped);
        Assert.Equal(1, await db.Transactions.CountAsync());
        Assert.Equal(1, await db.OutboxMessages.CountAsync());
        var intBal = await db.TranCatBalances.SingleAsync(b => b.AcctId == 10000000001L && b.TypeCd == "01" && b.CatCd == 5);
        Assert.Equal(12.50m, intBal.Balance);
    }

    [Fact]
    public async Task TransactionBatchEndpoints_RequireAdminRole_AndTriggerJobsOnDemand()
    {
        await using var factory = new TransactionApiFactory();
        using var userClient = factory.CreateAuthenticatedClient("USER0001", CardDemoRoles.User);
        using var adminClient = factory.CreateAuthenticatedClient("ADMIN001", CardDemoRoles.Admin);

        var runDate = new DateOnly(2026, 12, 22);

        // Non-admin receives 403
        var forbidden = await userClient.PostAsJsonAsync("/api/batch/posttran", new TriggerPostTranRequest(runDate));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Seed projections via DB scope
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TransactionDbContext>();
            SeedProjections(db, 10000000001L, "4000111122229999", 'Y', 0.00m, 5000.00m, "DEFAULT");
            await db.SaveChangesAsync();
        }

        // Stage pending transaction via Admin endpoint
        var stageRes = await adminClient.PostAsJsonAsync("/api/batch/pending-transactions",
            new StagePendingTransactionsRequest(runDate,
            [
                new StagePendingTransactionItem(
                    "HTTP202612220001", "01", 1, "Batch", "Coffee", 1200.00m,
                    null, "CAFE", "SEATTLE", "98109", "4000111122229999", null)
            ]));
        Assert.Equal(HttpStatusCode.Created, stageRes.StatusCode);

        // Trigger POSTTRAN
        var postRes = await adminClient.PostAsJsonAsync("/api/batch/posttran", new TriggerPostTranRequest(runDate));
        Assert.Equal(HttpStatusCode.OK, postRes.StatusCode);
        var postBody = await postRes.Content.ReadFromJsonAsync<DailyPostingResult>();
        Assert.NotNull(postBody);
        Assert.Equal(1, postBody.TranCount);
        Assert.Equal(0, postBody.RejectedCount);

        // Invalid period returns 400
        var badPeriod = await adminClient.PostAsJsonAsync("/api/batch/intcalc", new TriggerIntCalcRequest("2026-13"));
        Assert.Equal(HttpStatusCode.BadRequest, badPeriod.StatusCode);

        // Staging late transactions for an already-posted date is rejected with 409 Conflict
        var lateStageRes = await adminClient.PostAsJsonAsync(
            "/api/batch/pending-transactions",
            new StagePendingTransactionsRequest(
                runDate,
                [
                    new StagePendingTransactionItem(
                        "HTTP202612220002", "01", 1, "Batch", "Late Purchase", 50.00m,
                        null, "Store", "NYC", "10001", "4000111122229999", null)
                ]));
        Assert.Equal(HttpStatusCode.Conflict, lateStageRes.StatusCode);

        // Trigger INTCALC
        var intRes = await adminClient.PostAsJsonAsync("/api/batch/intcalc", new TriggerIntCalcRequest("2026-12"));
        Assert.Equal(HttpStatusCode.OK, intRes.StatusCode);
        var intBody = await intRes.Content.ReadFromJsonAsync<InterestCalculationResult>();
        Assert.NotNull(intBody);
        Assert.Equal(1, intBody.InterestTranCount);
        Assert.Equal(15.00m, intBody.TotalInterestAmount); // 1200 * 15 / 1200 = 15.00

        // List runs
        var runs = await adminClient.GetFromJsonAsync<List<BatchJobRun>>("/api/batch/runs");
        Assert.NotNull(runs);
        Assert.Equal(2, runs.Count);
    }

    [Fact]
    public async Task PostTran_AutoGeneratedTranId_AvoidsCollisionWithStagedExplicitIdInSameBatch()
    {
        await using var db = await CreateSeededDbAsync();
        SeedProjections(db, 10000000011L, "4000999900001111", 'Y', 0.00m, 5000.00m, "DEFAULT");
        await db.SaveChangesAsync();

        // Peek next sequence value by consuming one and predicting the subsequent value
        var consumed = await db.NextTransactionIdAsync();
        var nextPredicted = (long.Parse(consumed) + 1).ToString("D16");

        var runDate = new DateOnly(2026, 12, 23);
        var ts = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

        db.PendingBatchTransactions.AddRange(
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = nextPredicted,
                TypeCd = "01",
                CatCd = 1,
                Source = "Batch",
                Description = "Explicit colliding ID",
                Amt = 25.00m,
                CardNum = "4000999900001111",
                OrigTs = ts
            },
            new PendingBatchTransaction
            {
                Id = Guid.NewGuid(),
                RunDate = runDate,
                TranId = null, // Auto-generated; must skip nextPredicted
                TypeCd = "01",
                CatCd = 1,
                Source = "Batch",
                Description = "Auto-generated ID",
                Amt = 30.00m,
                CardNum = "4000999900001111",
                OrigTs = ts.AddMinutes(1)
            });
        await db.SaveChangesAsync();

        var job = new DailyPostingJob(db, TimeProvider.System, NullLogger<DailyPostingJob>.Instance);
        var result = await job.RunAsync(runDate);

        Assert.Equal(2, result.TranCount);
        Assert.Equal(0, result.RejectedCount);

        var txns = await db.Transactions.OrderBy(t => t.OrigTs).ToListAsync();
        Assert.Equal(2, txns.Count);
        Assert.Equal(nextPredicted, txns[0].TranId);
        Assert.NotEqual(nextPredicted, txns[1].TranId);
    }
}
