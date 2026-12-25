using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Batch;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Endpoints;
using CardDemo.Reporting.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CardDemo.Reporting.Api.Tests;

public sealed class StatementBatchWorkerTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static ReportingDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ReportingDbContext>()
            .UseInMemoryDatabase($"reporting-batch-tests-{Guid.NewGuid():N}")
            .Options;
        return new ReportingDbContext(options);
    }

    private static async Task SeedReadModelsAsync(ReportingDbContext db)
    {
        var now = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);

        db.DimCustomers.AddRange(
            new DimCustomer
            {
                CustId = 100000001L,
                FirstName = "JANE",
                MiddleName = "M",
                LastName = "DOE",
                AddrLine1 = "123 MAIN ST",
                AddrLine2 = "APT 4B",
                AddrLine3 = "SEATTLE",
                StateCd = "WA",
                CountryCd = "USA",
                Zip = "98109",
                FicoScore = 760,
                UpdatedAt = now
            },
            new DimCustomer
            {
                CustId = 100000002L,
                FirstName = "JOHN",
                LastName = "SMITH",
                AddrLine1 = "500 PINE ST",
                StateCd = "WA",
                CountryCd = "USA",
                Zip = "98101",
                FicoScore = 710,
                UpdatedAt = now
            });

        db.DimAccounts.AddRange(
            new DimAccount
            {
                AcctId = 10000000001L,
                ActiveStatus = 'Y',
                CurrBal = 350.00m,
                CreditLimit = 5000.00m,
                GroupId = "A000000000",
                UpdatedAt = now
            },
            new DimAccount
            {
                AcctId = 10000000002L,
                ActiveStatus = 'Y',
                CurrBal = 120.00m,
                CreditLimit = 2000.00m,
                GroupId = "DEFAULT",
                UpdatedAt = now
            },
            new DimAccount
            {
                AcctId = 10000000003L,
                ActiveStatus = 'N', // Inactive -> excluded
                CurrBal = 0.00m,
                CreditLimit = 1000.00m,
                GroupId = "DEFAULT",
                UpdatedAt = now
            });

        db.DimCards.AddRange(
            new DimCard
            {
                CardNum = "4000111122220001",
                AcctId = 10000000001L,
                CustId = 100000001L,
                EmbossedName = "JANE M DOE",
                ActiveStatus = 'Y',
                UpdatedAt = now
            },
            new DimCard
            {
                CardNum = "4000111122220002",
                AcctId = 10000000002L,
                CustId = 100000002L,
                EmbossedName = "JOHN SMITH",
                ActiveStatus = 'Y',
                UpdatedAt = now
            });

        db.FactTransactions.AddRange(
            // Account 1, in-period (2026-12)
            new FactTransaction
            {
                TranId = "TRN2026120000002",
                TypeCd = "01",
                CatCd = 1,
                Amt = 200.50m,
                CardNum = "4000111122220001",
                AcctId = 10000000001L,
                CustId = 100000001L,
                MerchantName = "FRESH MART",
                MerchantCity = "SEATTLE",
                OrigTs = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero),
                EventSource = "transaction.posted"
            },
            new FactTransaction
            {
                TranId = "TRN2026120000001",
                TypeCd = "02",
                CatCd = 2,
                Amt = -100.50m,
                CardNum = "4000111122220001",
                AcctId = 10000000001L,
                CustId = 100000001L,
                OrigTs = new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero),
                EventSource = "payment.billpaid"
            },
            // Account 1, out-of-period (2026-11) -> excluded from 2026-12
            new FactTransaction
            {
                TranId = "TRN2026110000001",
                TypeCd = "01",
                CatCd = 1,
                Amt = 999.00m,
                CardNum = "4000111122220001",
                AcctId = 10000000001L,
                CustId = 100000001L,
                MerchantName = "PRIOR MONTH",
                OrigTs = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero),
                EventSource = "transaction.posted"
            },
            // Account 2, in-period (2026-12)
            new FactTransaction
            {
                TranId = "TRN2026120000003",
                TypeCd = "01",
                CatCd = 1,
                Amt = 75.25m,
                CardNum = "4000111122220002",
                AcctId = 10000000002L,
                CustId = 100000002L,
                MerchantName = "BOOKSTORE",
                MerchantCity = "BELLEVUE",
                OrigTs = new DateTimeOffset(2026, 12, 15, 16, 0, 0, TimeSpan.Zero),
                EventSource = "transaction.posted"
            });

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task StatementGeneration_JoinsReadModels_FormatsLegacyTextAndHtml_PersistsStatements_AndEnqueuesOutbox()
    {
        await using var db = CreateDb();
        await SeedReadModelsAsync(db);

        var job = new StatementGenerationJob(db, TimeProvider.System, NullLogger<StatementGenerationJob>.Instance);
        var result = await job.RunAsync("2026-12");

        Assert.False(result.Skipped);
        Assert.Equal("2026-12", result.Period);
        Assert.Equal(2, result.StatementCount);
        Assert.Equal(ReportingBatchRunStatus.Completed, result.Status);

        var statements = await db.Statements.OrderBy(s => s.AcctId).ToListAsync();
        Assert.Equal(2, statements.Count);

        var stmt1 = statements[0];
        Assert.Equal(10000000001L, stmt1.AcctId);
        Assert.Equal("2026-12", stmt1.Period);
        Assert.Equal(new DateOnly(2026, 12, 1), stmt1.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 31), stmt1.PeriodEnd);
        Assert.Equal(250.00m, stmt1.OpeningBal);  // 350 - 200.50 + 100.50
        Assert.Equal(350.00m, stmt1.ClosingBal);
        Assert.Equal(200.50m, stmt1.TotalDebits);
        Assert.Equal(100.50m, stmt1.TotalCredits);
        Assert.Equal(2, stmt1.TranCount);
        Assert.Equal($"/api/statements/{stmt1.StatementId}", stmt1.StatementUrl);

        // Verify legacy CBSTM03A plain-text formatting & ordering (TRN2026120000001 before TRN2026120000002)
        Assert.NotNull(stmt1.PlainTextContent);
        Assert.Contains("START OF STATEMENT", stmt1.PlainTextContent);
        Assert.Contains("JANE M DOE", stmt1.PlainTextContent);
        Assert.Contains("123 MAIN ST", stmt1.PlainTextContent);
        Assert.Contains("Account ID         :10000000001", stmt1.PlainTextContent);
        Assert.Contains("FICO Score         :760", stmt1.PlainTextContent);
        Assert.Contains("Total EXP:", stmt1.PlainTextContent);
        Assert.Contains("END OF STATEMENT", stmt1.PlainTextContent);
        Assert.True(
            stmt1.PlainTextContent.IndexOf("TRN2026120000001", StringComparison.Ordinal) <
            stmt1.PlainTextContent.IndexOf("TRN2026120000002", StringComparison.Ordinal));
        Assert.DoesNotContain("TRN2026110000001", stmt1.PlainTextContent);

        // Verify legacy CBSTM03A HTML formatting
        Assert.NotNull(stmt1.HtmlContent);
        Assert.Contains("Statement for Account Number: 10000000001", stmt1.HtmlContent);
        Assert.Contains("Bank of XYZ", stmt1.HtmlContent);
        Assert.Contains("FRESH MART (SEATTLE)", stmt1.HtmlContent);
        Assert.Contains("End of Statement", stmt1.HtmlContent);

        // Verify outbox batch.statement.generated payloads
        var outbox = await db.OutboxMessages.Where(m => m.EventType == "batch.statement.generated").ToListAsync();
        Assert.Equal(2, outbox.Count);

        var payloads = outbox
            .Select(m => JsonSerializer.Deserialize<BatchStatementGenerated>(m.Payload, JsonOptions)!)
            .OrderBy(p => p.AcctId)
            .ToList();

        Assert.Equal(10000000001L, payloads[0].AcctId);
        Assert.Equal("2026-12", payloads[0].Period);
        Assert.Equal(stmt1.StatementUrl, payloads[0].StatementUrl);

        Assert.Equal(10000000002L, payloads[1].AcctId);
        Assert.Equal("2026-12", payloads[1].Period);
        Assert.Equal(statements[1].StatementUrl, payloads[1].StatementUrl);
    }

    [Fact]
    public async Task StatementGeneration_IsIdempotentOnRerun_AndSkipsPreExistingAcctPeriod()
    {
        await using var db = CreateDb();
        await SeedReadModelsAsync(db);

        // Pre-seed statement for account 1 for 2026-12 to verify per-(acct_id, period) idempotency
        db.Statements.Add(new Statement
        {
            StatementId = Guid.NewGuid(),
            AcctId = 10000000001L,
            Period = "2026-12",
            PeriodStart = new DateOnly(2026, 12, 1),
            PeriodEnd = new DateOnly(2026, 12, 31),
            OpeningBal = 250.00m,
            ClosingBal = 350.00m,
            TotalDebits = 200.50m,
            TotalCredits = 100.50m,
            TranCount = 2,
            StatementUrl = "/api/statements/preexisting",
            GeneratedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var job = new StatementGenerationJob(db, TimeProvider.System, NullLogger<StatementGenerationJob>.Instance);
        var first = await job.RunAsync("2026-12");
        var second = await job.RunAsync("2026-12");

        Assert.False(first.Skipped);
        Assert.Equal(1, first.StatementCount); // Only account 2 was generated
        Assert.True(second.Skipped);
        Assert.Equal(first.BatchRunId, second.BatchRunId);
        Assert.Equal(2, await db.Statements.CountAsync());
        Assert.Equal(1, await db.OutboxMessages.CountAsync()); // Only 1 event for account 2
        Assert.Equal(1, await db.BatchJobRuns.CountAsync());
    }

    [Fact]
    public async Task ReportingBatchEndpoints_RequireAdminRole_AndTriggerStatementsOnDemand()
    {
        await using var factory = new ReportingApiFactory();
        using var userClient = factory.CreateAuthenticatedClient("USER0001", CardDemoRoles.User);
        using var adminClient = factory.CreateAuthenticatedClient("ADMIN001", CardDemoRoles.Admin);

        var openPeriod = factory.FixedUtcNow.ToString("yyyy-MM");
        var closedPeriod = factory.FixedUtcNow.AddMonths(-1).ToString("yyyy-MM");

        // Non-admin gets 403
        var forbidden = await userClient.PostAsJsonAsync("/api/batch/statements", new TriggerStatementGenerationRequest(closedPeriod));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Invalid period returns 400
        var bad = await adminClient.PostAsJsonAsync("/api/batch/statements", new TriggerStatementGenerationRequest("2026-99"));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        // Open current billing month returns 400 (cannot finalize early)
        var openMonthRes = await adminClient.PostAsJsonAsync("/api/batch/statements", new TriggerStatementGenerationRequest(openPeriod));
        Assert.Equal(HttpStatusCode.BadRequest, openMonthRes.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
            await SeedReadModelsAsync(db);
        }

        // Trigger via Admin for a closed past month
        var res = await adminClient.PostAsJsonAsync("/api/batch/statements", new TriggerStatementGenerationRequest(closedPeriod));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<StatementGenerationResult>();
        Assert.NotNull(body);
        Assert.False(body.Skipped);
        Assert.Equal(2, body.StatementCount);

        // Trigger again -> skipped
        var res2 = await adminClient.PostAsJsonAsync("/api/batch/statements", new TriggerStatementGenerationRequest(closedPeriod));
        Assert.Equal(HttpStatusCode.OK, res2.StatusCode);
        var body2 = await res2.Content.ReadFromJsonAsync<StatementGenerationResult>();
        Assert.NotNull(body2);
        Assert.True(body2.Skipped);

        // Verify runs endpoint
        var runs = await adminClient.GetFromJsonAsync<List<BatchJobRun>>("/api/batch/runs");
        Assert.NotNull(runs);
        Assert.Single(runs);
        Assert.Equal(ReportingBatchJobNames.StatementGeneration, runs[0].JobName);
    }
}
