using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Account.Api.Tests;

public sealed class AccountEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task CreateGetUpdateDelete_Account_PersistsEnqueuesOutboxAndInvalidatesCache()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var create = new CreateAccountRequest(
            AcctId: 12345678901L,
            ActiveStatus: 'y',
            CurrBal: 125.50m,
            CreditLimit: 5000.00m,
            CashCreditLimit: 1000.00m,
            OpenDate: new DateOnly(2024, 1, 15),
            ExpirationDate: new DateOnly(2028, 1, 31),
            ReissueDate: null,
            CurrCycCredit: 125.50m,
            CurrCycDebit: 0m,
            AddrZip: "018956",
            GroupId: "GRP001");

        var createResp = await client.PostAsJsonAsync("/api/accounts", create);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var created = await createResp.Content.ReadFromJsonAsync<AccountResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(12345678901L, created.AcctId);
        Assert.Equal('Y', created.ActiveStatus);
        Assert.Equal(125.50m, created.CurrBal);

        // Verify Outbox has account.account.upserted
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
            var outbox = await db.OutboxMessages.SingleAsync();
            Assert.Equal("account.account.upserted", outbox.EventType);
            var evt = JsonSerializer.Deserialize<AccountUpserted>(outbox.Payload, JsonOptions);
            Assert.NotNull(evt);
            Assert.Equal(12345678901L, evt.AcctId);
            Assert.Equal('Y', evt.Status);
            Assert.Equal(125.50m, evt.CurrBal);
            Assert.Equal(5000.00m, evt.CreditLimit);
            Assert.Equal("GRP001", evt.GroupId);
        }

        // GET populates cache key acct:{id}
        var getResp = await client.GetAsync("/api/accounts/12345678901");
        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            var cached = await cache.GetAsync<AccountResponse>(CacheKeys.Account(12345678901L));
            Assert.NotNull(cached);
            Assert.Equal(125.50m, cached.CurrBal);
        }

        // PUT updates account, enqueues second outbox event, and invalidates cache
        var update = new UpdateAccountRequest(
            ActiveStatus: 'N',
            CurrBal: 250.00m,
            CreditLimit: 7500.00m,
            CashCreditLimit: 1500.00m,
            OpenDate: new DateOnly(2024, 1, 15),
            ExpirationDate: new DateOnly(2029, 1, 31),
            ReissueDate: new DateOnly(2026, 6, 1),
            CurrCycCredit: 250.00m,
            CurrCycDebit: 0m,
            AddrZip: "10001",
            GroupId: "GRP002");

        var updateResp = await client.PutAsJsonAsync("/api/accounts/12345678901", update);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<AccountResponse>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal('N', updated.ActiveStatus);
        Assert.Equal(250.00m, updated.CurrBal);
        Assert.Equal(7500.00m, updated.CreditLimit);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            Assert.Null(await cache.GetAsync<AccountResponse>(CacheKeys.Account(12345678901L)));

            var db = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
            Assert.Equal(2, await db.OutboxMessages.CountAsync());
        }

        // DELETE removes account and returns 204
        var deleteResp = await client.DeleteAsync("/api/accounts/12345678901");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var notFoundResp = await client.GetAsync("/api/accounts/12345678901");
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);
    }

    [Fact]
    public async Task GetAccount_ServesFromCacheAside_UntilInvalidated()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(
            AcctId: 20000000001L,
            ActiveStatus: 'Y',
            CurrBal: 100.00m,
            CreditLimit: 2000.00m,
            CashCreditLimit: 500.00m,
            OpenDate: null,
            ExpirationDate: null,
            ReissueDate: null,
            CurrCycCredit: 0m,
            CurrCycDebit: 0m,
            AddrZip: null,
            GroupId: "A"));

        // Prime cache
        var first = await client.GetFromJsonAsync<AccountResponse>("/api/accounts/20000000001", JsonOptions);
        Assert.Equal(100.00m, first!.CurrBal);

        // Mutate DB directly bypassing cache to verify cache-aside hit
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
            var entity = await db.Accounts.SingleAsync(a => a.AcctId == 20000000001L);
            entity.CurrBal = 999.00m;
            await db.SaveChangesAsync();
        }

        var cachedHit = await client.GetFromJsonAsync<AccountResponse>("/api/accounts/20000000001", JsonOptions);
        Assert.Equal(100.00m, cachedHit!.CurrBal);

        // Invalidate cache and verify fresh DB read
        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveAsync(CacheKeys.Account(20000000001L));
        }

        var fresh = await client.GetFromJsonAsync<AccountResponse>("/api/accounts/20000000001", JsonOptions);
        Assert.Equal(999.00m, fresh!.CurrBal);
    }

    [Fact]
    public async Task CreateAccount_DuplicateIdAndValidationErrors_ReturnExpectedStatusCodes()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var invalid = new CreateAccountRequest(
            AcctId: 1L,
            ActiveStatus: 'X',
            CurrBal: 0m,
            CreditLimit: -10m,
            CashCreditLimit: -5m,
            OpenDate: null,
            ExpirationDate: null,
            ReissueDate: null,
            CurrCycCredit: 0m,
            CurrCycDebit: 0m,
            AddrZip: "12345678901",
            GroupId: "12345678901");

        var badResp = await client.PostAsJsonAsync("/api/accounts", invalid);
        Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);

        var valid = invalid with
        {
            ActiveStatus = 'Y',
            CreditLimit = 1000m,
            CashCreditLimit = 200m,
            AddrZip = "12345",
            GroupId = "GRP1"
        };

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/accounts", valid)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/accounts", valid)).StatusCode);
    }

    [Fact]
    public async Task ListAccounts_SupportsFilteringAndPagination()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        for (var i = 1; i <= 3; i++)
        {
            await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(
                AcctId: 100 + i,
                ActiveStatus: i == 3 ? 'N' : 'Y',
                CurrBal: i * 10m,
                CreditLimit: 1000m,
                CashCreditLimit: 200m,
                OpenDate: null,
                ExpirationDate: null,
                ReissueDate: null,
                CurrCycCredit: 0m,
                CurrCycDebit: 0m,
                AddrZip: null,
                GroupId: i == 1 ? "VIP" : "STD"));
        }

        var active = await client.GetFromJsonAsync<PagedResponse<AccountResponse>>(
            "/api/accounts?status=Y&page=1&pageSize=1", JsonOptions);
        Assert.NotNull(active);
        Assert.Equal(2, active.TotalCount);
        Assert.Single(active.Items);
        Assert.Equal(101L, active.Items[0].AcctId);

        var vip = await client.GetFromJsonAsync<PagedResponse<AccountResponse>>(
            "/api/accounts?groupId=VIP", JsonOptions);
        Assert.NotNull(vip);
        Assert.Equal(1, vip.TotalCount);
        Assert.Equal(101L, vip.Items[0].AcctId);
    }

    [Fact]
    public async Task JwtAuth_EnforcesAuthenticationAndAdminOnlyDelete()
    {
        const string signingKey = "carddemo-phase3-test-signing-key-32bytes!";
        await using var factory = new AccountApiFactory(jwtSigningKey: signingKey);
        using var client = factory.CreateClient();

        // Unauthenticated -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts")).StatusCode);

        // User role -> can create & read, cannot delete (403)
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AccountApiFactory.CreateJwt(signingKey, "USER0001", CardDemoRoles.User));

        var createResp = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(
            AcctId: 50000000001L,
            ActiveStatus: 'Y',
            CurrBal: 0m,
            CreditLimit: 1000m,
            CashCreditLimit: 200m,
            OpenDate: null,
            ExpirationDate: null,
            ReissueDate: null,
            CurrCycCredit: 0m,
            CurrCycDebit: 0m,
            AddrZip: null,
            GroupId: null));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync("/api/accounts/50000000001")).StatusCode);

        // Admin role -> can delete (204)
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AccountApiFactory.CreateJwt(signingKey, "ADMIN001", CardDemoRoles.Admin));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/accounts/50000000001")).StatusCode);
    }

    [Fact]
    public async Task CreateAndUpdateAccount_RoundsFractionalCentsConsistentlyAcrossResponseAndOutbox()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var createResp = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(
            AcctId: 60000000001L,
            ActiveStatus: 'Y',
            CurrBal: 100.126m,
            CreditLimit: 5000.555m,
            CashCreditLimit: 1000.004m,
            OpenDate: null,
            ExpirationDate: null,
            ReissueDate: null,
            CurrCycCredit: 10.125m,
            CurrCycDebit: -5.556m,
            AddrZip: null,
            GroupId: "GRP1"));

        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<AccountResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(100.13m, created.CurrBal);
        Assert.Equal(5000.56m, created.CreditLimit);
        Assert.Equal(1000.00m, created.CashCreditLimit);
        Assert.Equal(10.13m, created.CurrCycCredit);
        Assert.Equal(-5.56m, created.CurrCycDebit);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
        var outbox = await db.OutboxMessages.SingleAsync();
        var evt = JsonSerializer.Deserialize<AccountUpserted>(outbox.Payload, JsonOptions);
        Assert.NotNull(evt);
        Assert.Equal(100.13m, evt.CurrBal);
        Assert.Equal(5000.56m, evt.CreditLimit);
    }

    [Fact]
    public async Task CreateAccount_AutoGeneratedId_DoesNotReuseDeletedId()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var req = new CreateAccountRequest(
            AcctId: null,
            ActiveStatus: 'Y',
            CurrBal: 0m,
            CreditLimit: 1000m,
            CashCreditLimit: 200m,
            OpenDate: null,
            ExpirationDate: null,
            ReissueDate: null,
            CurrCycCredit: 0m,
            CurrCycDebit: 0m,
            AddrZip: null,
            GroupId: null);

        var first = await (await client.PostAsJsonAsync("/api/accounts", req))
            .Content.ReadFromJsonAsync<AccountResponse>(JsonOptions);
        Assert.NotNull(first);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/accounts/{first.AcctId}")).StatusCode);

        var second = await (await client.PostAsJsonAsync("/api/accounts", req))
            .Content.ReadFromJsonAsync<AccountResponse>(JsonOptions);
        Assert.NotNull(second);
        Assert.True(second.AcctId > first.AcctId);
    }
}
