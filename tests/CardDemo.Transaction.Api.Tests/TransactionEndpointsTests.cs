using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Dtos;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Transaction.Api.Tests;

public sealed class TransactionEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static async Task SeedCardProjectionAsync(
        TransactionApiFactory factory,
        string cardNum,
        long acctId,
        long custId = 100000001L)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TransactionDbContext>();
        db.CardProjections.Add(new CardProjection
        {
            CardNum = cardNum,
            AcctId = acctId,
            CustId = custId
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task CreateGetList_Transaction_PersistsUpdatesCategoryBalanceAndEnqueuesOutbox()
    {
        await using var factory = new TransactionApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const string cardNum = "4000123456789012";
        const long acctId = 10000000001L;
        await SeedCardProjectionAsync(factory, cardNum, acctId);

        var origTs = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
        var procTs = new DateTimeOffset(2026, 12, 25, 10, 5, 0, TimeSpan.Zero);

        var createReq = new CreateTransactionRequest(
            TranId: null,
            CardNum: cardNum,
            AcctId: null,
            TypeCd: "01",
            CatCd: 1,
            Source: "POS",
            Description: "Coffee Roasters Purchase",
            Amt: 42.50m,
            MerchantId: 123456789L,
            MerchantName: "Coffee Roasters",
            MerchantCity: "Singapore",
            MerchantZip: "018956",
            OrigTs: origTs,
            ProcTs: procTs);

        var createResp = await client.PostAsJsonAsync("/api/transactions", createReq);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var created = await createResp.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(16, created.TranId.Length);
        Assert.Equal("01", created.TypeCd);
        Assert.Equal(1, created.CatCd);
        Assert.Equal(42.50m, created.Amt);
        Assert.Equal(cardNum, created.CardNum);
        Assert.Equal(acctId, created.AcctId);
        Assert.Equal("Purchase", created.TypeDescription);
        Assert.Equal("Regular Sales Draft", created.CategoryDescription);

        // Verify Outbox contains transaction.posted with matching fields
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TransactionDbContext>();
            var outbox = await db.OutboxMessages.SingleAsync();
            Assert.Equal("transaction.posted", outbox.EventType);
            var evt = JsonSerializer.Deserialize<TransactionPosted>(outbox.Payload, JsonOptions);
            Assert.NotNull(evt);
            Assert.Equal(created.TranId, evt.TranId);
            Assert.Equal("01", evt.TypeCd);
            Assert.Equal(1, evt.CatCd);
            Assert.Equal(42.50m, evt.Amt);
            Assert.Equal(cardNum, evt.CardNum);
            Assert.Equal(acctId, evt.AcctId);
            Assert.Equal(123456789L, evt.MerchantId);
            Assert.Equal("Coffee Roasters", evt.MerchantName);
            Assert.Equal("Singapore", evt.MerchantCity);
            Assert.Equal("018956", evt.MerchantZip);
            Assert.Equal(origTs, evt.OrigTs);

            var catBal = await db.TranCatBalances.SingleAsync();
            Assert.Equal(acctId, catBal.AcctId);
            Assert.Equal("01", catBal.TypeCd);
            Assert.Equal(1, catBal.CatCd);
            Assert.Equal(42.50m, catBal.Balance);
        }

        // Second transaction for same (acctId, typeCd, catCd) accumulates tran_cat_bal (including negative refund)
        var refundReq = createReq with
        {
            TranId = "0000000000000999",
            Amt = -10.25m,
            Description = "Partial adjustment"
        };
        var refundResp = await client.PostAsJsonAsync("/api/transactions", refundReq);
        Assert.Equal(HttpStatusCode.Created, refundResp.StatusCode);

        // Check category balances endpoint
        var balResp = await client.GetAsync($"/api/transactions/category-balances?acctId={acctId}&typeCd=01&catCd=1");
        Assert.Equal(HttpStatusCode.OK, balResp.StatusCode);
        var balances = await balResp.Content.ReadFromJsonAsync<List<TranCatBalResponse>>(JsonOptions);
        Assert.NotNull(balances);
        var singleBal = Assert.Single(balances);
        Assert.Equal(32.25m, singleBal.Balance);

        // GET single transaction
        var getResp = await client.GetAsync($"/api/transactions/{created.TranId}");
        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
        var fetched = await getResp.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.TranId, fetched.TranId);
        Assert.Equal("Purchase", fetched.TypeDescription);
        Assert.Equal("Regular Sales Draft", fetched.CategoryDescription);

        // Verify non-UTC offset timestamps are normalized to UTC
        var localOrig = new DateTimeOffset(2026, 12, 25, 18, 0, 0, TimeSpan.FromHours(8));
        var localProc = new DateTimeOffset(2026, 12, 25, 18, 5, 0, TimeSpan.FromHours(8));
        var localResp = await client.PostAsJsonAsync("/api/transactions", createReq with
        {
            TranId = "0000000000000998",
            OrigTs = localOrig,
            ProcTs = localProc
        });
        Assert.Equal(HttpStatusCode.Created, localResp.StatusCode);
        var localCreated = await localResp.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions);
        Assert.NotNull(localCreated);
        Assert.Equal(TimeSpan.Zero, localCreated.OrigTs.Offset);
        Assert.Equal(TimeSpan.Zero, localCreated.ProcTs.Offset);
        Assert.Equal(localOrig.ToUniversalTime(), localCreated.OrigTs);

        // GET non-existent transaction returns 404
        var missingResp = await client.GetAsync("/api/transactions/9999999999999999");
        Assert.Equal(HttpStatusCode.NotFound, missingResp.StatusCode);
    }

    [Fact]
    public async Task CreateTransaction_ByAcctIdOnly_ResolvesCardFromProjection()
    {
        await using var factory = new TransactionApiFactory();
        using var client = factory.CreateAuthenticatedClient(userId: "USER0001", role: CardDemoRoles.User);

        const string cardNum = "4000987654321098";
        const long acctId = 10000000002L;
        await SeedCardProjectionAsync(factory, cardNum, acctId);

        var req = new CreateTransactionRequest(
            TranId: "0000000000000100",
            CardNum: null,
            AcctId: acctId,
            TypeCd: "02",
            CatCd: 2,
            Source: "ONLINE",
            Description: "Online Bill Pay",
            Amt: -150.00m,
            MerchantId: null,
            MerchantName: null,
            MerchantCity: null,
            MerchantZip: null,
            OrigTs: null,
            ProcTs: null);

        var resp = await client.PostAsJsonAsync("/api/transactions", req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

        var created = await resp.Content.ReadFromJsonAsync<TransactionResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("0000000000000100", created.TranId);
        Assert.Equal(cardNum, created.CardNum);
        Assert.Equal(acctId, created.AcctId);
        Assert.Equal("Payment", created.TypeDescription);
        Assert.Equal("Electronic payment", created.CategoryDescription);
    }

    [Fact]
    public async Task CreateTransaction_ValidatesProjectionReferenceDataAndDuplicateId()
    {
        await using var factory = new TransactionApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const string cardNum = "4000111122223333";
        const long acctId = 10000000003L;
        await SeedCardProjectionAsync(factory, cardNum, acctId);

        var validBase = new CreateTransactionRequest(
            TranId: "0000000000000500",
            CardNum: cardNum,
            AcctId: acctId,
            TypeCd: "01",
            CatCd: 1,
            Source: "POS",
            Description: "Valid Purchase",
            Amt: 25.00m,
            MerchantId: 100,
            MerchantName: "Shop",
            MerchantCity: "NYC",
            MerchantZip: "10001",
            OrigTs: null,
            ProcTs: null);

        // Missing both cardNum and acctId -> 400
        var missingKey = await client.PostAsJsonAsync("/api/transactions", validBase with { CardNum = null, AcctId = null });
        Assert.Equal(HttpStatusCode.BadRequest, missingKey.StatusCode);

        // Unknown cardNum -> 400
        var unknownCard = await client.PostAsJsonAsync("/api/transactions", validBase with { CardNum = "4999999999999999", AcctId = null });
        Assert.Equal(HttpStatusCode.BadRequest, unknownCard.StatusCode);

        // Unknown acctId -> 400
        var unknownAcct = await client.PostAsJsonAsync("/api/transactions", validBase with { CardNum = null, AcctId = 99999999999L });
        Assert.Equal(HttpStatusCode.BadRequest, unknownAcct.StatusCode);

        // Mismatched cardNum + acctId -> 400
        var mismatched = await client.PostAsJsonAsync("/api/transactions", validBase with { AcctId = 10000000099L });
        Assert.Equal(HttpStatusCode.BadRequest, mismatched.StatusCode);

        // Unknown typeCd -> 400
        var unknownType = await client.PostAsJsonAsync("/api/transactions", validBase with { TypeCd = "99" });
        Assert.Equal(HttpStatusCode.BadRequest, unknownType.StatusCode);

        // Unknown catCd for valid typeCd -> 400
        var unknownCat = await client.PostAsJsonAsync("/api/transactions", validBase with { CatCd = 999 });
        Assert.Equal(HttpStatusCode.BadRequest, unknownCat.StatusCode);

        // Missing amt -> 400 (must not silently post 0)
        var missingAmt = await client.PostAsJsonAsync("/api/transactions", new
        {
            cardNum,
            acctId,
            typeCd = "01",
            catCd = 1,
            source = "POS",
            description = "Missing amount"
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingAmt.StatusCode);

        // Reserved route segments or URL-unsafe tranId -> 400
        var reservedId = await client.PostAsJsonAsync("/api/transactions", validBase with { TranId = "types" });
        Assert.Equal(HttpStatusCode.BadRequest, reservedId.StatusCode);

        var slashId = await client.PostAsJsonAsync("/api/transactions", validBase with { TranId = "TXN/123" });
        Assert.Equal(HttpStatusCode.BadRequest, slashId.StatusCode);

        // Valid creation succeeds -> 201, duplicate tranId -> 409
        var okResp = await client.PostAsJsonAsync("/api/transactions", validBase);
        Assert.Equal(HttpStatusCode.Created, okResp.StatusCode);

        var dupResp = await client.PostAsJsonAsync("/api/transactions", validBase);
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);
    }

    [Fact]
    public async Task ListTransactions_SupportsPaginationAndFilters()
    {
        await using var factory = new TransactionApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const string card1 = "4000000000000001";
        const string card2 = "4000000000000002";
        const long acct1 = 10000000010L;
        const long acct2 = 10000000020L;
        await SeedCardProjectionAsync(factory, card1, acct1);
        await SeedCardProjectionAsync(factory, card2, acct2);

        var t1 = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var t2 = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var t3 = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        await client.PostAsJsonAsync("/api/transactions", new CreateTransactionRequest(
            "0000000000000001", card1, null, "01", 1, "POS", "Txn 1", 10m, null, null, null, null, t1, t1));
        await client.PostAsJsonAsync("/api/transactions", new CreateTransactionRequest(
            "0000000000000002", card1, null, "01", 2, "ATM", "Txn 2", 20m, null, null, null, null, t2, t2));
        await client.PostAsJsonAsync("/api/transactions", new CreateTransactionRequest(
            "0000000000000003", card2, null, "05", 1, "WEB", "Txn 3", -5m, null, null, null, null, t3, t3));

        // Pagination
        var page1 = await client.GetFromJsonAsync<PagedResponse<TransactionResponse>>("/api/transactions?page=1&pageSize=2", JsonOptions);
        Assert.NotNull(page1);
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal("0000000000000001", page1.Items[0].TranId);
        Assert.Equal("0000000000000002", page1.Items[1].TranId);

        // Filter by acctId
        var byAcct = await client.GetFromJsonAsync<PagedResponse<TransactionResponse>>($"/api/transactions?acctId={acct1}", JsonOptions);
        Assert.NotNull(byAcct);
        Assert.Equal(2, byAcct.TotalCount);
        Assert.All(byAcct.Items, t => Assert.Equal(acct1, t.AcctId));

        // Filter by cardNum + catCd
        var byCardCat = await client.GetFromJsonAsync<PagedResponse<TransactionResponse>>($"/api/transactions?cardNum={card1}&typeCd=01&catCd=2", JsonOptions);
        Assert.NotNull(byCardCat);
        var match = Assert.Single(byCardCat.Items);
        Assert.Equal("0000000000000002", match.TranId);

        // Filter by tranId prefix
        var byTranId = await client.GetFromJsonAsync<PagedResponse<TransactionResponse>>("/api/transactions?tranId=0000000000000003", JsonOptions);
        Assert.NotNull(byTranId);
        Assert.Single(byTranId.Items);
        Assert.Equal(acct2, byTranId.Items[0].AcctId);

        // Filter by date range
        var byDate = await client.GetFromJsonAsync<PagedResponse<TransactionResponse>>(
            $"/api/transactions?from={Uri.EscapeDataString("2026-12-05T00:00:00Z")}&to={Uri.EscapeDataString("2026-12-15T00:00:00Z")}",
            JsonOptions);
        Assert.NotNull(byDate);
        Assert.Single(byDate.Items);
        Assert.Equal("0000000000000002", byDate.Items[0].TranId);
    }

    [Fact]
    public async Task ReferenceEndpoints_CacheAsideAndAdminUpsertInvalidation()
    {
        await using var factory = new TransactionApiFactory();
        using var adminClient = factory.CreateAuthenticatedClient("ADMIN001", CardDemoRoles.Admin);
        using var userClient = factory.CreateAuthenticatedClient("USER0001", CardDemoRoles.User);

        // Seeded legacy types (7) and categories (18) are available
        var types = await userClient.GetFromJsonAsync<List<TranTypeResponse>>("/api/transactions/types", JsonOptions);
        Assert.NotNull(types);
        Assert.Equal(7, types.Count);

        var categories = await userClient.GetFromJsonAsync<List<TranCategoryResponse>>("/api/transactions/categories", JsonOptions);
        Assert.NotNull(categories);
        Assert.Equal(18, categories.Count);

        var type01Cats = await userClient.GetFromJsonAsync<List<TranCategoryResponse>>("/api/transactions/types/01/categories", JsonOptions);
        Assert.NotNull(type01Cats);
        Assert.Equal(5, type01Cats.Count);

        // GET type/category populates Redis cache keys trantype:{typeCd} and trancat:{typeCd}:{catCd}
        var type01 = await userClient.GetFromJsonAsync<TranTypeResponse>("/api/transactions/types/01", JsonOptions);
        Assert.Equal("Purchase", type01?.Description);

        var cat0101 = await userClient.GetFromJsonAsync<TranCategoryResponse>("/api/transactions/types/01/categories/1", JsonOptions);
        Assert.Equal("Regular Sales Draft", cat0101?.Description);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            var cachedType = await cache.GetAsync<TranTypeResponse>(CacheKeys.TranType("01"));
            var cachedCat = await cache.GetAsync<TranCategoryResponse>(CacheKeys.TranCat("01", 1));
            Assert.NotNull(cachedType);
            Assert.Equal("Purchase", cachedType.Description);
            Assert.NotNull(cachedCat);
            Assert.Equal("Regular Sales Draft", cachedCat.Description);
        }

        // Non-admin cannot upsert reference data -> 403
        var userPutType = await userClient.PutAsJsonAsync("/api/transactions/types/01", new UpsertTranTypeRequest("Updated"));
        Assert.Equal(HttpStatusCode.Forbidden, userPutType.StatusCode);

        var userPutCat = await userClient.PutAsJsonAsync("/api/transactions/types/01/categories/1", new UpsertTranCategoryRequest("Updated"));
        Assert.Equal(HttpStatusCode.Forbidden, userPutCat.StatusCode);

        // Admin PUT updates and invalidates cache keys
        var adminPutType = await adminClient.PutAsJsonAsync("/api/transactions/types/01", new UpsertTranTypeRequest("Retail Purchase"));
        Assert.Equal(HttpStatusCode.OK, adminPutType.StatusCode);

        var adminPutCat = await adminClient.PutAsJsonAsync("/api/transactions/types/01/categories/1", new UpsertTranCategoryRequest("Standard Sales Draft"));
        Assert.Equal(HttpStatusCode.OK, adminPutCat.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            Assert.Null(await cache.GetAsync<TranTypeResponse>(CacheKeys.TranType("01")));
            Assert.Null(await cache.GetAsync<TranCategoryResponse>(CacheKeys.TranCat("01", 1)));
        }

        // Re-fetching returns updated values
        var updatedType = await userClient.GetFromJsonAsync<TranTypeResponse>("/api/transactions/types/01", JsonOptions);
        var updatedCat = await userClient.GetFromJsonAsync<TranCategoryResponse>("/api/transactions/types/01/categories/1", JsonOptions);
        Assert.Equal("Retail Purchase", updatedType?.Description);
        Assert.Equal("Standard Sales Draft", updatedCat?.Description);

        // Admin can add a new type and category (returns 201)
        var newTypeResp = await adminClient.PutAsJsonAsync("/api/transactions/types/08", new UpsertTranTypeRequest("Fee"));
        Assert.Equal(HttpStatusCode.Created, newTypeResp.StatusCode);

        var newCatResp = await adminClient.PutAsJsonAsync("/api/transactions/types/08/categories/1", new UpsertTranCategoryRequest("Annual Fee"));
        Assert.Equal(HttpStatusCode.Created, newCatResp.StatusCode);
    }

    [Fact]
    public async Task Endpoints_RequireJwtAuthentication()
    {
        await using var factory = new TransactionApiFactory();
        using var anonClient = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/transactions/types")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/transactions/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.PostAsJsonAsync("/api/transactions", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonClient.GetAsync("/")).StatusCode);
    }
}
