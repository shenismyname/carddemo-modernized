using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Xunit;

namespace CardDemo.BuildingBlocks.Tests;

public sealed class ContractsAndBuildingBlocksTests
{
    private sealed class TestMessagingDbContext(DbContextOptions<TestMessagingDbContext> options)
        : DbContext(options), IMessagingDbContext
    {
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
        public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ConfigureOutboxAndInbox(usePostgresJsonb: false);
        }
    }

    [Fact]
    public void EventTypeRegistry_ContainsAll11SpecEvents()
    {
        string[] expected =
        [
            "identity.user.created",
            "identity.user.updated",
            "identity.user.deleted",
            "account.customer.upserted",
            "account.account.upserted",
            "card.card.upserted",
            "card.xref.upserted",
            "transaction.posted",
            "payment.billpaid",
            "batch.posting.completed",
            "batch.statement.generated"
        ];

        Assert.Equal(expected.Length, EventTypeRegistry.AllEventTypeNames.Count);
        foreach (var name in expected)
        {
            var type = EventTypeRegistry.Resolve(name);
            Assert.Equal(name, EventTypeRegistry.GetEventTypeName(type));
        }
    }

    [Fact]
    public void CacheKeys_MatchSpecPatterns()
    {
        Assert.Equal("trantype:01", CacheKeys.TranType("01"));
        Assert.Equal("trancat:01:1", CacheKeys.TranCat("01", 1));
        Assert.Equal("acct:12345678901", CacheKeys.Account(12345678901));
        Assert.Equal("card:4000123456789012", CacheKeys.Card("4000123456789012"));
        Assert.Equal("xref:4000123456789012", CacheKeys.Xref("4000123456789012"));
        Assert.Equal("menu:Admin", CacheKeys.Menu(CardDemoRoles.Admin));
        Assert.Equal("auth:revoked:ADMIN001", CacheKeys.RevokedUser("admin001"));
    }

    [Fact]
    public void Roles_MapLegacyUserType()
    {
        Assert.Equal(CardDemoRoles.Admin, CardDemoRoles.FromLegacyUserType('A'));
        Assert.Equal(CardDemoRoles.Admin, CardDemoRoles.FromLegacyUserType('a'));
        Assert.Equal(CardDemoRoles.User, CardDemoRoles.FromLegacyUserType('U'));
    }

    [Fact]
    public async Task RedisCacheService_GetOrSet_CachesAndInvalidates()
    {
        IDistributedCache distributed = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var cache = new RedisCacheService(distributed);
        var calls = 0;

        var first = await cache.GetOrSetAsync("trancat:01:1", _ =>
        {
            calls++;
            return Task.FromResult<string?>("Regular Sales Draft");
        });
        var second = await cache.GetOrSetAsync("trancat:01:1", _ =>
        {
            calls++;
            return Task.FromResult<string?>("Should Not Run");
        });

        Assert.Equal("Regular Sales Draft", first);
        Assert.Equal("Regular Sales Draft", second);
        Assert.Equal(1, calls);

        await cache.RemoveAsync("trancat:01:1");
        Assert.Null(await cache.GetAsync<string>("trancat:01:1"));
    }

    [Fact]
    public async Task OutboxAndInbox_PersistAndDeduplicate()
    {
        var dbOptions = new DbContextOptionsBuilder<TestMessagingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var db = new TestMessagingDbContext(dbOptions);
        var evt = new TransactionPosted(
            TranId: "0000000000000001",
            TypeCd: "01",
            CatCd: 1,
            Amt: 42.50m,
            CardNum: "4000123456789012",
            AcctId: 12345678901,
            MerchantId: 99,
            MerchantName: "Test Merchant",
            MerchantCity: "Singapore",
            MerchantZip: "018956",
            OrigTs: DateTimeOffset.UtcNow);

        db.EnqueueOutbox(evt);
        await db.SaveChangesAsync();

        var stored = await db.OutboxMessages.SingleAsync();
        Assert.Equal(evt.EventId, stored.Id);
        Assert.Equal("transaction.posted", stored.EventType);
        Assert.Null(stored.PublishedAt);

        var inbox = new EfInboxStore<TestMessagingDbContext>(db);
        Assert.True(await inbox.TryRecordAsync(evt.EventId));
        Assert.False(await inbox.TryRecordAsync(evt.EventId));
        Assert.True(await inbox.HasProcessedAsync(evt.EventId));
    }

    private sealed class StubEntityNameFormatter : IEntityNameFormatter
    {
        public string FormatEntityName<T>() => $"default:{typeof(T).Name}";
    }

    private sealed record NonEventMessage(string Value);

    [Fact]
    public void EventEntityNameFormatter_UsesEventTypeForConcreteEvents_AndDelegatesForAbstractAndNonEvents()
    {
        var formatter = new EventEntityNameFormatter(new StubEntityNameFormatter());

        Assert.Equal("identity.user.created", formatter.FormatEntityName<IdentityUserCreated>());
        Assert.Equal("transaction.posted", formatter.FormatEntityName<TransactionPosted>());
        Assert.Equal("default:EventBase", formatter.FormatEntityName<EventBase>());
        Assert.Equal("default:IEvent", formatter.FormatEntityName<IEvent>());
        Assert.Equal("default:NonEventMessage", formatter.FormatEntityName<NonEventMessage>());
    }

    [Fact]
    public async Task RedisTokenRevocationStore_RejectsTokensIssuedAtOrBeforeRevocation_AllowsNewerTokens()
    {
        IDistributedCache distributed = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var cache = new RedisCacheService(distributed);
        var store = new RedisTokenRevocationStore(Options.Create(new JwtOptions { AccessTokenMinutes = 15 }), cache);

        var t0 = DateTimeOffset.UtcNow;
        Assert.False(await store.IsTokenRevokedAsync("ADMIN001", t0.ToUnixTimeMilliseconds()));

        await store.RevokeUserTokensAsync("admin001", t0);

        Assert.True(await store.IsTokenRevokedAsync("ADMIN001", t0.AddMilliseconds(-500).ToUnixTimeMilliseconds()));
        Assert.True(await store.IsTokenRevokedAsync("ADMIN001", t0.ToUnixTimeMilliseconds()));
        Assert.False(await store.IsTokenRevokedAsync("ADMIN001", t0.AddMilliseconds(1).ToUnixTimeMilliseconds()));
        Assert.False(await store.IsTokenRevokedAsync("OTHER001", t0.ToUnixTimeMilliseconds()));
    }

    private sealed class RecordingCacheService : ICacheService
    {
        public TimeSpan? LastTtl { get; private set; }

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<T?>(default);

        public Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
        {
            LastTtl = ttl;
            return Task.CompletedTask;
        }

        public Task<T?> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T?>> factory, TimeSpan? ttl = null, CancellationToken cancellationToken = default) =>
            factory(cancellationToken);

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    [Fact]
    public async Task RedisTokenRevocationStore_NonPositiveAccessTokenMinutes_FallsBackToDefault15MinuteTtl()
    {
        var recordingCache = new RecordingCacheService();
        var store = new RedisTokenRevocationStore(
            Options.Create(new JwtOptions { AccessTokenMinutes = 0 }),
            recordingCache);

        await store.RevokeUserTokensAsync("ADMIN001", DateTimeOffset.UtcNow);

        Assert.Equal(TimeSpan.FromMinutes(17), recordingCache.LastTtl);
    }
}
