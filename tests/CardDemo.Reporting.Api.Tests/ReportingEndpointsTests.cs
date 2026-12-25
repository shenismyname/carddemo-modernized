using System.Net;
using System.Net.Http.Json;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Dtos;
using CardDemo.Reporting.Api.Entities;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Reporting.Api.Tests;

public sealed class ReportingEndpointsTests
{
    private static async Task SeedSampleDataAsync(ReportingApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();

        db.DimCustomers.AddRange(
            new DimCustomer
            {
                CustId = 100000001L,
                FirstName = "Alice",
                MiddleName = "M",
                LastName = "Carter",
                StateCd = "NY",
                UpdatedAt = DateTimeOffset.UtcNow
            },
            new DimCustomer
            {
                CustId = 100000002L,
                FirstName = "Bob",
                LastName = "Miller",
                StateCd = "TX",
                UpdatedAt = DateTimeOffset.UtcNow
            });

        db.DimAccounts.AddRange(
            new DimAccount
            {
                AcctId = 10000000001L,
                ActiveStatus = 'Y',
                CurrBal = 350.00m,
                CreditLimit = 5000.00m,
                GroupId = "GRP01",
                UpdatedAt = DateTimeOffset.UtcNow
            },
            new DimAccount
            {
                AcctId = 10000000002L,
                ActiveStatus = 'Y',
                CurrBal = 120.00m,
                CreditLimit = 3000.00m,
                GroupId = "GRP02",
                UpdatedAt = DateTimeOffset.UtcNow
            });

        db.DimCards.AddRange(
            new DimCard
            {
                CardNum = "4000123456789012",
                AcctId = 10000000001L,
                CustId = 100000001L,
                EmbossedName = "ALICE CARTER",
                ExpirationDate = new DateOnly(2028, 12, 31),
                ActiveStatus = 'Y',
                UpdatedAt = DateTimeOffset.UtcNow
            },
            new DimCard
            {
                CardNum = "4000999988887777",
                AcctId = 10000000002L,
                CustId = 100000002L,
                EmbossedName = "BOB MILLER",
                ExpirationDate = new DateOnly(2027, 6, 30),
                ActiveStatus = 'Y',
                UpdatedAt = DateTimeOffset.UtcNow
            });

        db.FactTransactions.AddRange(
            // Prior year (2025)
            new FactTransaction
            {
                TranId = "0000000000000001",
                TypeCd = "01",
                CatCd = 1,
                Amt = 50.00m,
                CardNum = "4000123456789012",
                AcctId = 10000000001L,
                CustId = 100000001L,
                MerchantName = "OLD SHOP",
                OrigTs = new DateTimeOffset(2025, 11, 15, 10, 0, 0, TimeSpan.Zero),
                EventSource = "transaction.posted"
            },
            // Same year, earlier month (2026-03)
            new FactTransaction
            {
                TranId = "0000000000000002",
                TypeCd = "01",
                CatCd = 1,
                Amt = 100.00m,
                CardNum = "4000123456789012",
                AcctId = 10000000001L,
                CustId = 100000001L,
                MerchantName = "SPRING MART",
                OrigTs = new DateTimeOffset(2026, 3, 20, 12, 0, 0, TimeSpan.Zero),
                EventSource = "transaction.posted"
            },
            // Current month (2026-06) - Account 1 purchase
            new FactTransaction
            {
                TranId = "0000000000000003",
                TypeCd = "01",
                CatCd = 1,
                Amt = 200.50m,
                CardNum = "4000123456789012",
                AcctId = 10000000001L,
                CustId = 100000001L,
                MerchantName = "SUMMER STORE",
                OrigTs = new DateTimeOffset(2026, 6, 5, 14, 30, 0, TimeSpan.Zero),
                EventSource = "transaction.posted"
            },
            // Current month (2026-06) - Account 1 payment
            new FactTransaction
            {
                TranId = "0000000000000004",
                TypeCd = "02",
                CatCd = 2,
                Amt = 150.00m,
                CardNum = "4000123456789012",
                AcctId = 10000000001L,
                CustId = 100000001L,
                MerchantName = "BILL PAYMENT - ONLINE",
                OrigTs = new DateTimeOffset(2026, 6, 10, 18, 0, 0, TimeSpan.Zero),
                EventSource = "payment.billpaid"
            },
            // Current month (2026-06) - Account 2 purchase on end-of-month
            new FactTransaction
            {
                TranId = "0000000000000005",
                TypeCd = "01",
                CatCd = 2,
                Amt = 75.25m,
                CardNum = "4000999988887777",
                AcctId = 10000000002L,
                CustId = 100000002L,
                MerchantName = "CITY CAFE",
                OrigTs = new DateTimeOffset(2026, 6, 30, 23, 15, 0, TimeSpan.Zero),
                EventSource = "transaction.posted"
            });

        db.Statements.AddRange(
            new Statement
            {
                StatementId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                AcctId = 10000000001L,
                Period = "2026-05",
                PeriodStart = new DateOnly(2026, 5, 1),
                PeriodEnd = new DateOnly(2026, 5, 31),
                OpeningBal = 100.00m,
                ClosingBal = 250.00m,
                TotalDebits = 200.00m,
                TotalCredits = 50.00m,
                TranCount = 4,
                StatementUrl = "/statements/10000000001/2026-05.pdf",
                GeneratedAt = new DateTimeOffset(2026, 6, 1, 2, 0, 0, TimeSpan.Zero)
            },
            new Statement
            {
                StatementId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                AcctId = 10000000001L,
                Period = "2026-06",
                PeriodStart = new DateOnly(2026, 6, 1),
                PeriodEnd = new DateOnly(2026, 6, 30),
                OpeningBal = 250.00m,
                ClosingBal = 350.00m,
                TotalDebits = 200.50m,
                TotalCredits = 100.50m,
                TranCount = 2,
                StatementUrl = "/statements/10000000001/2026-06.pdf",
                GeneratedAt = new DateTimeOffset(2026, 7, 1, 2, 0, 0, TimeSpan.Zero)
            },
            new Statement
            {
                StatementId = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                AcctId = 10000000002L,
                Period = "2026-06",
                PeriodStart = new DateOnly(2026, 6, 1),
                PeriodEnd = new DateOnly(2026, 6, 30),
                OpeningBal = 44.75m,
                ClosingBal = 120.00m,
                TotalDebits = 75.25m,
                TotalCredits = 0.00m,
                TranCount = 1,
                StatementUrl = "/statements/10000000002/2026-06.pdf",
                GeneratedAt = new DateTimeOffset(2026, 7, 1, 2, 0, 0, TimeSpan.Zero)
            });

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Endpoints_RequireAuthentication()
    {
        await using var factory = new ReportingApiFactory();
        var client = factory.CreateClient();

        var reportResp = await client.GetAsync("/api/reports/transactions?from=2026-06-01&to=2026-06-30");
        Assert.Equal(HttpStatusCode.Unauthorized, reportResp.StatusCode);

        var stmtResp = await client.GetAsync("/api/statements");
        Assert.Equal(HttpStatusCode.Unauthorized, stmtResp.StatusCode);
    }

    [Fact]
    public async Task GetTransactionReport_CustomDateRange_ReturnsJoinedMetadataTotalsGroupsAndPagination()
    {
        await using var factory = new ReportingApiFactory();
        await SeedSampleDataAsync(factory);
        var client = factory.CreateAuthenticatedClient();

        var resp = await client.GetAsync("/api/reports/transactions?from=2026-06-01&to=2026-06-30&page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<TransactionReportResponse>();
        Assert.NotNull(body);
        Assert.Equal("custom", body.ReportType);
        Assert.Equal(3, body.TotalCount);
        Assert.Equal(425.75m, body.TotalAmount);
        Assert.Equal(2, body.Items.Count);
        Assert.Equal(2, body.Groups.Count);

        // Totals and groups reflect all 3 matching rows even on pageSize=2
        Assert.Equal("10000000001", body.Groups[0].GroupKey);
        Assert.Equal(2, body.Groups[0].TransactionCount);
        Assert.Equal(350.50m, body.Groups[0].TotalAmount);
        Assert.Equal("10000000002", body.Groups[1].GroupKey);
        Assert.Equal(1, body.Groups[1].TransactionCount);
        Assert.Equal(75.25m, body.Groups[1].TotalAmount);

        // Dimension metadata joined into DTO
        var first = body.Items[0];
        Assert.Equal("0000000000000003", first.TranId);
        Assert.Equal("Alice M Carter", first.CustomerName);
        Assert.Equal("ALICE CARTER", first.EmbossedName);
        Assert.Equal('Y', first.AccountStatus);
        Assert.Equal("GRP01", first.AccountGroupId);

        // Page 2 contains the remaining item (including end-of-day 2026-06-30T23:15:00Z)
        var page2 = await client.GetFromJsonAsync<TransactionReportResponse>(
            "/api/reports/transactions?from=2026-06-01&to=2026-06-30&page=2&pageSize=2");
        Assert.NotNull(page2);
        Assert.Single(page2.Items);
        Assert.Equal("0000000000000005", page2.Items[0].TranId);
        Assert.Equal("Bob Miller", page2.Items[0].CustomerName);
    }

    [Fact]
    public async Task GetTransactionReport_MonthlyAndYearlyPresets_FilterCorrectly()
    {
        await using var factory = new ReportingApiFactory(
            fixedUtcNow: new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        await SeedSampleDataAsync(factory);
        var client = factory.CreateAuthenticatedClient();

        var monthly = await client.GetFromJsonAsync<TransactionReportResponse>(
            "/api/reports/transactions?preset=monthly");
        Assert.NotNull(monthly);
        Assert.Equal("monthly", monthly.ReportType);
        Assert.Equal(3, monthly.TotalCount);
        Assert.Equal(425.75m, monthly.TotalAmount);

        var yearly = await client.GetFromJsonAsync<TransactionReportResponse>(
            "/api/reports/transactions?preset=yearly");
        Assert.NotNull(yearly);
        Assert.Equal("yearly", yearly.ReportType);
        Assert.Equal(4, yearly.TotalCount);
        Assert.Equal(525.75m, yearly.TotalAmount);
    }

    [Fact]
    public async Task GetTransactionReport_GroupByTypeAndCard_ReturnsExpectedGroups()
    {
        await using var factory = new ReportingApiFactory();
        await SeedSampleDataAsync(factory);
        var client = factory.CreateAuthenticatedClient();

        var byType = await client.GetFromJsonAsync<TransactionReportResponse>(
            "/api/reports/transactions?from=2026-06-01&to=2026-06-30&groupBy=type");
        Assert.NotNull(byType);
        Assert.Equal(2, byType.Groups.Count);
        Assert.Equal("01", byType.Groups[0].GroupKey);
        Assert.Equal(2, byType.Groups[0].TransactionCount);
        Assert.Equal(275.75m, byType.Groups[0].TotalAmount);
        Assert.Equal("02", byType.Groups[1].GroupKey);
        Assert.Equal(1, byType.Groups[1].TransactionCount);
        Assert.Equal(150.00m, byType.Groups[1].TotalAmount);

        var byCard = await client.GetFromJsonAsync<TransactionReportResponse>(
            "/api/reports/transactions?from=2026-06-01&to=2026-06-30&groupBy=card");
        Assert.NotNull(byCard);
        Assert.Equal(2, byCard.Groups.Count);
        Assert.Equal("4000123456789012", byCard.Groups[0].GroupKey);

        var none = await client.GetFromJsonAsync<TransactionReportResponse>(
            "/api/reports/transactions?from=2026-06-01&to=2026-06-30&groupBy=none");
        Assert.NotNull(none);
        Assert.Empty(none.Groups);
    }

    [Fact]
    public async Task GetTransactionReport_InvertedDateRangeAndInvalidParams_Return400()
    {
        await using var factory = new ReportingApiFactory();
        var client = factory.CreateAuthenticatedClient();

        var inverted = await client.GetAsync("/api/reports/transactions?from=2026-06-30&to=2026-06-01");
        Assert.Equal(HttpStatusCode.BadRequest, inverted.StatusCode);

        var badPreset = await client.GetAsync("/api/reports/transactions?preset=weekly");
        Assert.Equal(HttpStatusCode.BadRequest, badPreset.StatusCode);

        var missingCustomBounds = await client.GetAsync("/api/reports/transactions?preset=custom&from=2026-06-01");
        Assert.Equal(HttpStatusCode.BadRequest, missingCustomBounds.StatusCode);

        var badGroupBy = await client.GetAsync("/api/reports/transactions?from=2026-06-01&to=2026-06-30&groupBy=merchant");
        Assert.Equal(HttpStatusCode.BadRequest, badGroupBy.StatusCode);
    }

    [Fact]
    public async Task GetStatements_FiltersByAcctIdAndPeriod_AndValidatesPeriod()
    {
        await using var factory = new ReportingApiFactory();
        await SeedSampleDataAsync(factory);
        var client = factory.CreateAuthenticatedClient();

        var byAcct = await client.GetFromJsonAsync<PagedResponse<StatementResponse>>(
            "/api/statements?acctId=10000000001");
        Assert.NotNull(byAcct);
        Assert.Equal(2, byAcct.TotalCount);
        Assert.Equal("2026-06", byAcct.Items[0].Period);
        Assert.Equal("2026-05", byAcct.Items[1].Period);
        Assert.Equal('Y', byAcct.Items[0].AccountStatus);
        Assert.Equal("GRP01", byAcct.Items[0].AccountGroupId);

        var byPeriod = await client.GetFromJsonAsync<PagedResponse<StatementResponse>>(
            "/api/statements?period=2026-06");
        Assert.NotNull(byPeriod);
        Assert.Equal(2, byPeriod.TotalCount);

        var byBoth = await client.GetFromJsonAsync<PagedResponse<StatementResponse>>(
            "/api/statements?acctId=10000000002&period=2026-06");
        Assert.NotNull(byBoth);
        Assert.Single(byBoth.Items);
        Assert.Equal(120.00m, byBoth.Items[0].ClosingBal);

        var detail = await client.GetFromJsonAsync<StatementResponse>(
            "/api/statements/11111111-1111-1111-1111-111111111111");
        Assert.NotNull(detail);
        Assert.Equal("2026-05", detail.Period);

        var notFound = await client.GetAsync($"/api/statements/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);

        var invalidPeriod = await client.GetAsync("/api/statements?period=2026-13");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPeriod.StatusCode);
    }
}
