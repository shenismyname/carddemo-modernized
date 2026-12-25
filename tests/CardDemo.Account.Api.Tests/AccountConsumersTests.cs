using System.Text.Json;
using CardDemo.Account.Api.Consumers;
using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CardDemo.Account.Api.Tests;

public sealed class AccountConsumersTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static (AccountDbContext Db, IInboxStore Inbox, ICacheService Cache) CreateDeps()
    {
        var dbOptions = new DbContextOptionsBuilder<AccountDbContext>()
            .UseInMemoryDatabase($"consumer-tests-{Guid.NewGuid():N}")
            .Options;
        var db = new AccountDbContext(dbOptions);
        var inbox = new EfInboxStore<AccountDbContext>(db);
        var distributed = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var cache = new RedisCacheService(distributed);
        return (db, inbox, cache);
    }

    [Fact]
    public async Task TransactionPostedConsumer_PositiveAndNegativeAmounts_UpdateBalancesEnqueueOutboxInvalidateCacheAndDeduplicate()
    {
        var (db, inbox, cache) = CreateDeps();
        await using var _ = db;

        var account = new Entities.Account
        {
            AcctId = 10000000001L,
            ActiveStatus = 'Y',
            CurrBal = 100.00m,
            CreditLimit = 5000.00m,
            CashCreditLimit = 1000.00m,
            CurrCycCredit = 100.00m,
            CurrCycDebit = 0m,
            GroupId = "GRP1"
        };
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        await cache.SetAsync(CacheKeys.Account(account.AcctId), AccountResponse.FromEntity(account));

        var consumer = new TransactionPostedConsumer(
            db,
            inbox,
            cache,
            NullLogger<TransactionPostedConsumer>.Instance);

        var purchaseEvent = new TransactionPosted(
            TranId: "0000000000000001",
            TypeCd: "01",
            CatCd: 1,
            Amt: 55.25m,
            CardNum: "4000123456789012",
            AcctId: account.AcctId,
            MerchantId: 100,
            MerchantName: "Coffee Shop",
            MerchantCity: "Singapore",
            MerchantZip: "018956",
            OrigTs: DateTimeOffset.UtcNow);

        await consumer.Consume(CreateConsumeContext(purchaseEvent));
        // Redeliver same EventId -> must be deduplicated by Inbox!
        await consumer.Consume(CreateConsumeContext(purchaseEvent));

        var reloaded = await db.Accounts.SingleAsync(a => a.AcctId == account.AcctId);
        Assert.Equal(155.25m, reloaded.CurrBal);
        Assert.Equal(155.25m, reloaded.CurrCycCredit);
        Assert.Equal(0m, reloaded.CurrCycDebit);
        Assert.Null(await cache.GetAsync<AccountResponse>(CacheKeys.Account(account.AcctId)));

        // Negative amount (refund) updates CurrBal and CurrCycDebit
        await cache.SetAsync(CacheKeys.Account(account.AcctId), AccountResponse.FromEntity(reloaded));
        var refundEvent = purchaseEvent with
        {
            EventId = Guid.NewGuid(),
            TranId = "0000000000000002",
            Amt = -20.00m
        };

        await consumer.Consume(CreateConsumeContext(refundEvent));

        reloaded = await db.Accounts.SingleAsync(a => a.AcctId == account.AcctId);
        Assert.Equal(135.25m, reloaded.CurrBal);
        Assert.Equal(155.25m, reloaded.CurrCycCredit);
        Assert.Equal(-20.00m, reloaded.CurrCycDebit);
        Assert.Null(await cache.GetAsync<AccountResponse>(CacheKeys.Account(account.AcctId)));

        var outboxEvents = await db.OutboxMessages.OrderBy(o => o.OccurredAt).ToListAsync();
        Assert.Equal(2, outboxEvents.Count);
        Assert.All(outboxEvents, o => Assert.Equal("account.account.upserted", o.EventType));

        var lastEvt = JsonSerializer.Deserialize<AccountUpserted>(outboxEvents[^1].Payload, JsonOptions);
        Assert.Equal(135.25m, lastEvt!.CurrBal);
    }

    [Fact]
    public async Task PaymentBillPaidConsumer_SubtractsFromCurrBal_InvalidatesCacheAndDeduplicates()
    {
        var (db, inbox, cache) = CreateDeps();
        await using var _ = db;

        var account = new Entities.Account
        {
            AcctId = 10000000002L,
            ActiveStatus = 'Y',
            CurrBal = 300.00m,
            CreditLimit = 5000.00m,
            CashCreditLimit = 1000.00m,
            CurrCycCredit = 300.00m,
            CurrCycDebit = 0m
        };
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        await cache.SetAsync(CacheKeys.Account(account.AcctId), AccountResponse.FromEntity(account));

        var consumer = new PaymentBillPaidConsumer(
            db,
            inbox,
            cache,
            NullLogger<PaymentBillPaidConsumer>.Instance);

        var paymentEvent = new PaymentBillPaid(
            AcctId: account.AcctId,
            Amount: 300.00m,
            TranId: "0000000000000099",
            PaidTs: DateTimeOffset.UtcNow);

        await consumer.Consume(CreateConsumeContext(paymentEvent));
        // Duplicate delivery -> ignored
        await consumer.Consume(CreateConsumeContext(paymentEvent));

        var reloaded = await db.Accounts.SingleAsync(a => a.AcctId == account.AcctId);
        Assert.Equal(0.00m, reloaded.CurrBal);
        Assert.Null(await cache.GetAsync<AccountResponse>(CacheKeys.Account(account.AcctId)));

        var outbox = await db.OutboxMessages.SingleAsync();
        Assert.Equal("account.account.upserted", outbox.EventType);
        var evt = JsonSerializer.Deserialize<AccountUpserted>(outbox.Payload, JsonOptions);
        Assert.Equal(0.00m, evt!.CurrBal);
        Assert.Equal(paymentEvent.TranId, evt.LastPaymentTranId);
    }

    [Fact]
    public async Task AccountUpsertedCacheInvalidationConsumer_RemovesCacheEntryAndDeduplicates()
    {
        var (db, inbox, cache) = CreateDeps();
        await using var _ = db;

        var acctId = 10000000003L;
        var cachedDto = new AccountResponse(acctId, 'Y', 50m, 1000m, 200m, null, null, null, 0m, 0m, null, null);
        await cache.SetAsync(CacheKeys.Account(acctId), cachedDto);

        var consumer = new AccountUpsertedCacheInvalidationConsumer(
            inbox,
            cache,
            NullLogger<AccountUpsertedCacheInvalidationConsumer>.Instance);

        var evt = new AccountUpserted(acctId, 'Y', 75m, 1000m, null);
        await consumer.Consume(CreateConsumeContext(evt));
        Assert.Null(await cache.GetAsync<AccountResponse>(CacheKeys.Account(acctId)));

        // Re-populate cache and redeliver same EventId -> deduplicated by Inbox
        await cache.SetAsync(CacheKeys.Account(acctId), cachedDto);
        await consumer.Consume(CreateConsumeContext(evt));
        Assert.NotNull(await cache.GetAsync<AccountResponse>(CacheKeys.Account(acctId)));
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
