using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.Card.Api.Data;
using CardDemo.Card.Api.Dtos;
using CardDemo.Card.Api.Entities;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Card.Api.Tests;

public sealed class CardEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task CreateGetUpdateDelete_CardAndXref_PersistsEnqueuesOutboxAndInvalidatesCaches()
    {
        await using var factory = new CardApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const string cardNum = "0500024453765740";
        var create = new CreateCardRequest(
            CardNum: cardNum,
            AcctId: 50L,
            CvvCd: 747,
            EmbossedName: "Aniya Von",
            ExpirationDate: new DateOnly(2028, 3, 9),
            ActiveStatus: 'y',
            CustId: 50L);

        var createResp = await client.PostAsJsonAsync("/api/cards", create);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var created = await createResp.Content.ReadFromJsonAsync<CardResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(cardNum, created.CardNum);
        Assert.Equal(50L, created.AcctId);
        Assert.Equal("Aniya Von", created.EmbossedName);
        Assert.Equal(new DateOnly(2028, 3, 9), created.ExpirationDate);
        Assert.Equal('Y', created.ActiveStatus);

        // Verify CVV is stored in DB but never exposed in HTTP response payloads
        var rawGetBody = await (await client.GetAsync($"/api/cards/{cardNum}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("cvvCd", rawGetBody, StringComparison.OrdinalIgnoreCase);

        // Verify Outbox has card.card.upserted and card.xref.upserted
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CardDbContext>();
            var outbox = await db.OutboxMessages.OrderBy(o => o.EventType).ToListAsync();
            Assert.Equal(2, outbox.Count);
            Assert.Equal("card.card.upserted", outbox[0].EventType);
            Assert.Equal("card.xref.upserted", outbox[1].EventType);

            var cardEvt = JsonSerializer.Deserialize<CardUpserted>(outbox[0].Payload, JsonOptions);
            Assert.NotNull(cardEvt);
            Assert.Equal(cardNum, cardEvt.CardNum);
            Assert.Equal(50L, cardEvt.AcctId);
            Assert.Equal("Aniya Von", cardEvt.EmbossedName);
            Assert.Equal(new DateOnly(2028, 3, 9), cardEvt.ExpDate);
            Assert.Equal('Y', cardEvt.Status);

            var xrefEvt = JsonSerializer.Deserialize<CardXrefUpserted>(outbox[1].Payload, JsonOptions);
            Assert.NotNull(xrefEvt);
            Assert.Equal(cardNum, xrefEvt.CardNum);
            Assert.Equal(50L, xrefEvt.CustId);
            Assert.Equal(50L, xrefEvt.AcctId);
        }

        // GET populates cache key card:{cardNum} and GET /xref populates xref:{cardNum}
        var getResp = await client.GetAsync($"/api/cards/{cardNum}");
        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);

        var getXrefResp = await client.GetAsync($"/api/cards/{cardNum}/xref");
        Assert.Equal(HttpStatusCode.OK, getXrefResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            var cachedCard = await cache.GetAsync<CardResponse>(CacheKeys.Card(cardNum));
            Assert.NotNull(cachedCard);
            Assert.Equal("Aniya Von", cachedCard.EmbossedName);

            var cachedXref = await cache.GetAsync<CardXrefResponse>(CacheKeys.Xref(cardNum));
            Assert.NotNull(cachedXref);
            Assert.Equal(50L, cachedXref.CustId);
        }

        // PUT updates card, enqueues card.card.upserted, and invalidates card:{cardNum}
        var update = new UpdateCardRequest(
            EmbossedName: "Aniya Updated",
            ExpirationDate: new DateOnly(2030, 12, 31),
            ActiveStatus: 'n',
            CvvCd: 123);

        var updateResp = await client.PutAsJsonAsync($"/api/cards/{cardNum}", update);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<CardResponse>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("Aniya Updated", updated.EmbossedName);
        Assert.Equal(new DateOnly(2030, 12, 31), updated.ExpirationDate);
        Assert.Equal('N', updated.ActiveStatus);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            Assert.Null(await cache.GetAsync<CardResponse>(CacheKeys.Card(cardNum)));

            var db = scope.ServiceProvider.GetRequiredService<CardDbContext>();
            Assert.Equal(3, await db.OutboxMessages.CountAsync());
        }

        // PUT /xref with mismatched acctId must be rejected with 400
        var mismatchedXrefResp = await client.PutAsJsonAsync(
            $"/api/cards/{cardNum}/xref",
            new UpsertCardXrefRequest(CustId: 77L, AcctId: 999L));
        Assert.Equal(HttpStatusCode.BadRequest, mismatchedXrefResp.StatusCode);

        // PUT /xref updates xref, enqueues card.xref.upserted, and invalidates xref:{cardNum}
        var xrefUpdateResp = await client.PutAsJsonAsync(
            $"/api/cards/{cardNum}/xref",
            new UpsertCardXrefRequest(CustId: 77L, AcctId: 50L));
        Assert.Equal(HttpStatusCode.OK, xrefUpdateResp.StatusCode);
        var updatedXref = await xrefUpdateResp.Content.ReadFromJsonAsync<CardXrefResponse>(JsonOptions);
        Assert.NotNull(updatedXref);
        Assert.Equal(77L, updatedXref.CustId);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            Assert.Null(await cache.GetAsync<CardXrefResponse>(CacheKeys.Xref(cardNum)));

            var db = scope.ServiceProvider.GetRequiredService<CardDbContext>();
            Assert.Equal(4, await db.OutboxMessages.CountAsync());
        }

        // DELETE removes card and xref and returns 204
        var deleteResp = await client.DeleteAsync($"/api/cards/{cardNum}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/cards/{cardNum}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/cards/{cardNum}/xref")).StatusCode);
    }

    [Fact]
    public async Task GetCardAndXref_ServeFromCacheAside_UntilInvalidated()
    {
        await using var factory = new CardApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const string cardNum = "4000123456789012";
        var createResp = await client.PostAsJsonAsync("/api/cards", new CreateCardRequest(
            CardNum: cardNum,
            AcctId: 10000000001L,
            CvvCd: 321,
            EmbossedName: "Jane Doe",
            ExpirationDate: new DateOnly(2029, 6, 30),
            ActiveStatus: 'Y',
            CustId: 100000001L));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        // Prime both caches
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/cards/{cardNum}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/cards/{cardNum}/xref")).StatusCode);

        // Mutate DB directly behind the cache
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CardDbContext>();
            var card = await db.Cards.SingleAsync(c => c.CardNum == cardNum);
            card.EmbossedName = "DB Mutated";
            var xref = await db.CardXrefs.SingleAsync(x => x.CardNum == cardNum);
            xref.CustId = 200000002L;
            await db.SaveChangesAsync();
        }

        // Still served from cache
        var cachedCard = await client.GetFromJsonAsync<CardResponse>($"/api/cards/{cardNum}", JsonOptions);
        Assert.Equal("Jane Doe", cachedCard!.EmbossedName);
        var cachedXref = await client.GetFromJsonAsync<CardXrefResponse>($"/api/cards/{cardNum}/xref", JsonOptions);
        Assert.Equal(100000001L, cachedXref!.CustId);

        // Invalidate caches -> fresh DB values returned
        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveAsync(CacheKeys.Card(cardNum));
            await cache.RemoveAsync(CacheKeys.Xref(cardNum));
        }

        var freshCard = await client.GetFromJsonAsync<CardResponse>($"/api/cards/{cardNum}", JsonOptions);
        Assert.Equal("DB Mutated", freshCard!.EmbossedName);
        var freshXref = await client.GetFromJsonAsync<CardXrefResponse>($"/api/cards/{cardNum}/xref", JsonOptions);
        Assert.Equal(200000002L, freshXref!.CustId);
    }

    [Fact]
    public async Task ListCards_SupportsPaginationAndFilters()
    {
        await using var factory = new CardApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        await client.PostAsJsonAsync("/api/cards", new CreateCardRequest(
            "4000000000000001", 1001L, 111, "Alice Smith", new DateOnly(2028, 1, 1), 'Y'));
        await client.PostAsJsonAsync("/api/cards", new CreateCardRequest(
            "4000000000000002", 1001L, 222, "Alice Second", new DateOnly(2028, 2, 1), 'N'));
        await client.PostAsJsonAsync("/api/cards", new CreateCardRequest(
            "4000000000000003", 1002L, 333, "Bob Jones", new DateOnly(2028, 3, 1), 'Y'));

        var paged = await client.GetFromJsonAsync<PagedResponse<CardResponse>>("/api/cards?page=1&pageSize=2", JsonOptions);
        Assert.NotNull(paged);
        Assert.Equal(3, paged.TotalCount);
        Assert.Equal(2, paged.Items.Count);
        Assert.Equal("4000000000000001", paged.Items[0].CardNum);

        var byAcct = await client.GetFromJsonAsync<PagedResponse<CardResponse>>("/api/cards?acctId=1001", JsonOptions);
        Assert.Equal(2, byAcct!.TotalCount);

        var byAcctAndStatus = await client.GetFromJsonAsync<PagedResponse<CardResponse>>("/api/cards?acctId=1001&status=n", JsonOptions);
        Assert.Equal(1, byAcctAndStatus!.TotalCount);
        Assert.Equal("4000000000000002", byAcctAndStatus.Items[0].CardNum);

        var byCardNum = await client.GetFromJsonAsync<PagedResponse<CardResponse>>("/api/cards?cardNum=4000000000000003", JsonOptions);
        Assert.Equal(1, byCardNum!.TotalCount);
        Assert.Equal(1002L, byCardNum.Items[0].AcctId);

        // Invalid filter returns 400
        var invalidCardFilter = await client.GetAsync("/api/cards?cardNum=1234");
        Assert.Equal(HttpStatusCode.BadRequest, invalidCardFilter.StatusCode);
    }

    [Fact]
    public async Task CreateAndUpdateCard_EnforcesLegacyCocrdUpcValidationRules()
    {
        await using var factory = new CardApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        // Invalid create payload: bad cardNum, bad acctId, bad cvv, non-alpha name, out-of-range expiry year, bad status
        var invalidCreate = new CreateCardRequest(
            CardNum: "12345",
            AcctId: 0,
            CvvCd: 1000,
            EmbossedName: "John Doe 123!",
            ExpirationDate: new DateOnly(1949, 12, 31),
            ActiveStatus: 'X',
            CustId: 0);

        var createResp = await client.PostAsJsonAsync("/api/cards", invalidCreate);
        Assert.Equal(HttpStatusCode.BadRequest, createResp.StatusCode);
        var problemBody = await createResp.Content.ReadAsStringAsync();
        Assert.Contains("cardNum", problemBody);
        Assert.Contains("acctId", problemBody);
        Assert.Contains("cvvCd", problemBody);
        Assert.Contains("embossedName", problemBody);
        Assert.Contains("expirationDate", problemBody);
        Assert.Contains("activeStatus", problemBody);
        Assert.Contains("custId", problemBody);

        // Omitting cvvCd in JSON must be rejected rather than defaulting to 0
        var missingCvvResp = await client.PostAsJsonAsync("/api/cards", new
        {
            cardNum = "4111222233339999",
            acctId = 100L,
            embossedName = "Missing Cvv",
            expirationDate = "2028-05-01",
            activeStatus = 'Y'
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingCvvResp.StatusCode);
        Assert.Contains("cvvCd", await missingCvvResp.Content.ReadAsStringAsync());

        // All-zero card number rejected
        var zeroCardResp = await client.PostAsJsonAsync("/api/cards", new CreateCardRequest(
            CardNum: "0000000000000000",
            AcctId: 100L,
            CvvCd: 100,
            EmbossedName: "Valid Name",
            ExpirationDate: new DateOnly(2028, 5, 1),
            ActiveStatus: 'Y'));
        Assert.Equal(HttpStatusCode.BadRequest, zeroCardResp.StatusCode);

        // Create a valid card, then verify duplicate returns 409 and invalid PUT returns 400
        const string validCardNum = "4111222233334444";
        var validCreate = new CreateCardRequest(
            CardNum: validCardNum,
            AcctId: 100L,
            CvvCd: 003,
            EmbossedName: "Carter Veum",
            ExpirationDate: new DateOnly(2027, 3, 13),
            ActiveStatus: 'Y');

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/cards", validCreate)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/cards", validCreate)).StatusCode);

        // COCRDUPC update validation: digits in name, year > 2099, status not Y/N
        var invalidUpdate = new UpdateCardRequest(
            EmbossedName: "Carter 2nd",
            ExpirationDate: new DateOnly(2100, 1, 1),
            ActiveStatus: 'Z',
            CvvCd: -1);
        var updateResp = await client.PutAsJsonAsync($"/api/cards/{validCardNum}", invalidUpdate);
        Assert.Equal(HttpStatusCode.BadRequest, updateResp.StatusCode);
    }

    [Fact]
    public async Task Endpoints_RequireJwtAuth_AndAdminOnlyDelete()
    {
        await using var factory = new CardApiFactory();
        using var anonClient = factory.CreateClient();
        using var userClient = factory.CreateAuthenticatedClient("USER0001", CardDemoRoles.User);
        using var adminClient = factory.CreateAuthenticatedClient("ADMIN001", CardDemoRoles.Admin);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/cards")).StatusCode);

        const string cardNum = "5111222233334444";
        var createResp = await userClient.PostAsJsonAsync("/api/cards", new CreateCardRequest(
            CardNum: cardNum,
            AcctId: 500L,
            CvvCd: 555,
            EmbossedName: "Regular User",
            ExpirationDate: new DateOnly(2029, 10, 1),
            ActiveStatus: 'Y'));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        // Regular User cannot DELETE -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.DeleteAsync($"/api/cards/{cardNum}")).StatusCode);

        // Admin can DELETE -> 204 NoContent
        Assert.Equal(HttpStatusCode.NoContent, (await adminClient.DeleteAsync($"/api/cards/{cardNum}")).StatusCode);
    }

    [Fact]
    public async Task GetAccountProjection_ReturnsProjectedAccountOr404()
    {
        await using var factory = new CardApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/cards/accounts/999/projection")).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CardDbContext>();
            db.AccountProjections.Add(new AccountProjection
            {
                AcctId = 999L,
                Status = 'Y',
                GroupId = "GRP999"
            });
            await db.SaveChangesAsync();
        }

        var resp = await client.GetAsync("/api/cards/accounts/999/projection");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var projection = await resp.Content.ReadFromJsonAsync<AccountProjectionResponse>(JsonOptions);
        Assert.NotNull(projection);
        Assert.Equal(999L, projection.AcctId);
        Assert.Equal('Y', projection.Status);
        Assert.Equal("GRP999", projection.GroupId);
    }
}
