using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Card.Api.Consumers;
using CardDemo.Card.Api.Data;
using CardDemo.Card.Api.Dtos;
using CardDemo.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CardDemo.Card.Api.Tests;

public sealed class CardConsumersTests
{
    private static (CardDbContext Db, IInboxStore Inbox, ICacheService Cache) CreateDeps()
    {
        var dbOptions = new DbContextOptionsBuilder<CardDbContext>()
            .UseInMemoryDatabase($"card-consumer-tests-{Guid.NewGuid():N}")
            .Options;
        var db = new CardDbContext(dbOptions);
        var inbox = new EfInboxStore<CardDbContext>(db);
        var distributed = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var cache = new RedisCacheService(distributed);
        return (db, inbox, cache);
    }

    [Fact]
    public async Task AccountUpsertedConsumer_InsertsUpdatesAndDeduplicatesAccountProjection()
    {
        var (db, inbox, _) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountUpsertedConsumer(
            db,
            inbox,
            NullLogger<AccountUpsertedConsumer>.Instance);

        var firstEvent = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'y',
            CurrBal: 120.50m,
            CreditLimit: 5000.00m,
            GroupId: " GRP01 ");

        await consumer.Consume(CreateConsumeContext(firstEvent));

        var projection = await db.AccountProjections.SingleAsync(p => p.AcctId == 10000000001L);
        Assert.Equal('Y', projection.Status);
        Assert.Equal("GRP01", projection.GroupId);

        // Update with a new EventId
        var updateEvent = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'n',
            CurrBal: 0m,
            CreditLimit: 5000.00m,
            GroupId: "GRP02");

        await consumer.Consume(CreateConsumeContext(updateEvent));

        projection = await db.AccountProjections.SingleAsync(p => p.AcctId == 10000000001L);
        Assert.Equal('N', projection.Status);
        Assert.Equal("GRP02", projection.GroupId);

        // Redeliver firstEvent (duplicate EventId) -> must NOT overwrite the newer projection
        await consumer.Consume(CreateConsumeContext(firstEvent));

        projection = await db.AccountProjections.SingleAsync(p => p.AcctId == 10000000001L);
        Assert.Equal('N', projection.Status);
        Assert.Equal("GRP02", projection.GroupId);

        // Out-of-order older event with a NEW EventId -> must NOT overwrite newer projection
        var staleEvent = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'Y',
            CurrBal: 999m,
            CreditLimit: 5000.00m,
            GroupId: "STALE")
        {
            OccurredAt = updateEvent.OccurredAt.AddSeconds(-10)
        };
        await consumer.Consume(CreateConsumeContext(staleEvent));

        projection = await db.AccountProjections.SingleAsync(p => p.AcctId == 10000000001L);
        Assert.Equal('N', projection.Status);
        Assert.Equal("GRP02", projection.GroupId);
        Assert.Equal(3, await db.InboxMessages.CountAsync());
    }

    [Fact]
    public async Task CardUpsertedCacheInvalidationConsumer_RemovesCardCacheAndDeduplicates()
    {
        var (db, inbox, cache) = CreateDeps();
        await using var _ = db;

        const string cardNum = "4000123456789012";
        var cachedDto = new CardResponse(cardNum, 1001L, "Jane Doe", new DateOnly(2028, 12, 31), 'Y');
        await cache.SetAsync(CacheKeys.Card(cardNum), cachedDto);

        var consumer = new CardUpsertedCacheInvalidationConsumer(
            inbox,
            cache,
            NullLogger<CardUpsertedCacheInvalidationConsumer>.Instance);

        var evt = new CardUpserted(cardNum, 1001L, "Jane Doe", new DateOnly(2028, 12, 31), 'Y');
        await consumer.Consume(CreateConsumeContext(evt));
        Assert.Null(await cache.GetAsync<CardResponse>(CacheKeys.Card(cardNum)));

        // Re-populate cache and redeliver same EventId -> deduplicated by Inbox
        await cache.SetAsync(CacheKeys.Card(cardNum), cachedDto);
        await consumer.Consume(CreateConsumeContext(evt));
        Assert.NotNull(await cache.GetAsync<CardResponse>(CacheKeys.Card(cardNum)));
    }

    [Fact]
    public async Task CardXrefUpsertedCacheInvalidationConsumer_RemovesXrefCacheAndDeduplicates()
    {
        var (db, inbox, cache) = CreateDeps();
        await using var _ = db;

        const string cardNum = "4000123456789012";
        var cachedDto = new CardXrefResponse(cardNum, 5001L, 1001L);
        await cache.SetAsync(CacheKeys.Xref(cardNum), cachedDto);

        var consumer = new CardXrefUpsertedCacheInvalidationConsumer(
            inbox,
            cache,
            NullLogger<CardXrefUpsertedCacheInvalidationConsumer>.Instance);

        var evt = new CardXrefUpserted(cardNum, 5001L, 1001L);
        await consumer.Consume(CreateConsumeContext(evt));
        Assert.Null(await cache.GetAsync<CardXrefResponse>(CacheKeys.Xref(cardNum)));

        // Re-populate cache and redeliver same EventId -> deduplicated by Inbox
        await cache.SetAsync(CacheKeys.Xref(cardNum), cachedDto);
        await consumer.Consume(CreateConsumeContext(evt));
        Assert.NotNull(await cache.GetAsync<CardXrefResponse>(CacheKeys.Xref(cardNum)));
    }

    private static ConsumeContext<T> CreateConsumeContext<T>(T message) where T : class =>
        new TestConsumeContext<T>(message);

    private sealed class TestConsumeContext<T>(T message) : ConsumeContext<T> where T : class
    {
        public T Message { get; } = message;
        public CancellationToken CancellationToken => CancellationToken.None;
        public Guid? MessageId => Guid.NewGuid();
        public Guid? RequestId => null;
        public Guid? CorrelationId => null;
        public Guid? ConversationId => null;
        public Guid? InitiatorId => null;
        public DateTime? ExpirationTime => null;
        public Uri? SourceAddress => null;
        public Uri? DestinationAddress => null;
        public Uri? ResponseAddress => null;
        public Uri? FaultAddress => null;
        public DateTime? SentTime => DateTime.UtcNow;
        public Headers Headers => EmptyHeaders.Instance;
        public HostInfo Host => null!;
        public ReceiveContext ReceiveContext => null!;
        public SerializerContext SerializerContext => null!;
        public Task ConsumeCompleted => Task.CompletedTask;
        public void AddConsumeTask(Task task) { }
        public IEnumerable<string> SupportedMessageTypes => [typeof(T).FullName!];
        public bool HasMessageType(Type messageType) => messageType.IsAssignableFrom(typeof(T));
        public bool TryGetMessage<TMessage>(out ConsumeContext<TMessage> consumeContext) where TMessage : class
        {
            consumeContext = null!;
            return false;
        }
        public bool HasPayloadType(Type payloadType) => false;
        public bool TryGetPayload<TPayload>(out TPayload payload) where TPayload : class { payload = null!; return false; }
        public TPayload GetOrAddPayload<TPayload>(PayloadFactory<TPayload> payloadFactory) where TPayload : class => payloadFactory();
        public TPayload AddOrUpdatePayload<TPayload>(PayloadFactory<TPayload> addFactory, UpdatePayloadFactory<TPayload> updateFactory) where TPayload : class => addFactory();
        public ConnectHandle ConnectPublishObserver(IPublishObserver observer) => null!;
        public ConnectHandle ConnectSendObserver(ISendObserver observer) => null!;
        public Task<ISendEndpoint> GetSendEndpoint(Uri address) => throw new NotSupportedException();
        public Task NotifyConsumed<TMessage>(ConsumeContext<TMessage> context, TimeSpan duration, string consumerType) where TMessage : class => Task.CompletedTask;
        public Task NotifyFaulted<TMessage>(ConsumeContext<TMessage> context, TimeSpan duration, string consumerType, Exception exception) where TMessage : class => Task.CompletedTask;
        public Task NotifyConsumed(TimeSpan duration, string consumerType) => Task.CompletedTask;
        public Task NotifyFaulted(TimeSpan duration, string consumerType, Exception exception) => Task.CompletedTask;
        public Task Publish<TMessage>(TMessage message, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(TMessage message, IPipe<PublishContext<TMessage>> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(TMessage message, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish(object message, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish(object message, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish(object message, Type messageType, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish(object message, Type messageType, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task Publish<TMessage>(object values, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(object values, IPipe<PublishContext<TMessage>> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public Task Publish<TMessage>(object values, IPipe<PublishContext> publishPipe, CancellationToken cancellationToken = default) where TMessage : class => Task.CompletedTask;
        public void Respond<TMessage>(TMessage message) where TMessage : class { }
        public Task RespondAsync<TMessage>(TMessage message) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(TMessage message, IPipe<SendContext<TMessage>> sendPipe) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(TMessage message, IPipe<SendContext> sendPipe) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync(object message) => Task.CompletedTask;
        public Task RespondAsync(object message, Type messageType) => Task.CompletedTask;
        public Task RespondAsync(object message, IPipe<SendContext> sendPipe) => Task.CompletedTask;
        public Task RespondAsync(object message, Type messageType, IPipe<SendContext> sendPipe) => Task.CompletedTask;
        public Task RespondAsync<TMessage>(object values) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(object values, IPipe<SendContext<TMessage>> sendPipe) where TMessage : class => Task.CompletedTask;
        public Task RespondAsync<TMessage>(object values, IPipe<SendContext> sendPipe) where TMessage : class => Task.CompletedTask;
    }

    private sealed class EmptyHeaders : Headers
    {
        public static readonly EmptyHeaders Instance = new();
        public IEnumerable<KeyValuePair<string, object>> GetAll() => [];
        public bool TryGetHeader(string key, out object value) { value = null!; return false; }
        public T? Get<T>(string key, T? defaultValue = default) where T : class => defaultValue;
        public T? Get<T>(string key, T? defaultValue = null) where T : struct => defaultValue;
        public IEnumerator<HeaderValue> GetEnumerator() => Enumerable.Empty<HeaderValue>().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
