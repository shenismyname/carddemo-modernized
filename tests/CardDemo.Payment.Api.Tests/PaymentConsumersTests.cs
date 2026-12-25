using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Consumers;
using CardDemo.Payment.Api.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CardDemo.Payment.Api.Tests;

public sealed class PaymentConsumersTests
{
    private static (PaymentDbContext Db, IInboxStore Inbox) CreateDeps()
    {
        var dbOptions = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseInMemoryDatabase($"payment-consumer-tests-{Guid.NewGuid():N}")
            .Options;
        var db = new PaymentDbContext(dbOptions);
        var inbox = new EfInboxStore<PaymentDbContext>(db);
        return (db, inbox);
    }

    [Fact]
    public async Task AccountUpsertedConsumer_InsertsUpdatesDeduplicatesAndIgnoresStaleEvents()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);

        var t1 = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
        var t2 = t1.AddMinutes(5);
        var t0 = t1.AddMinutes(-5);

        var evt1 = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'y',
            CurrBal: 500.25m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1
        };

        await consumer.Consume(CreateConsumeContext(evt1));
        // Duplicate EventId -> ignored by Inbox
        await consumer.Consume(CreateConsumeContext(evt1));

        var proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(10000000001L, proj.AcctId);
        Assert.Equal('Y', proj.Status);
        Assert.Equal(500.25m, proj.CurrBal);
        Assert.Equal(t1, proj.LastEventOccurredAt);

        // Newer event updates projection
        var evt2 = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'Y',
            CurrBal: 750.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t2
        };
        await consumer.Consume(CreateConsumeContext(evt2));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(750.00m, proj.CurrBal);
        Assert.Equal(t2, proj.LastEventOccurredAt);

        // Out-of-order older event with distinct EventId -> ignored
        var staleEvt = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'N',
            CurrBal: 100.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t0
        };
        await consumer.Consume(CreateConsumeContext(staleEvt));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Equal('Y', proj.Status);
        Assert.Equal(750.00m, proj.CurrBal);
        Assert.Equal(t2, proj.LastEventOccurredAt);
    }

    [Fact]
    public async Task TransactionPostedConsumer_UpdatesBalanceDeduplicatesAndSkipsOlderThanSnapshot()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var accountConsumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);
        var txnConsumer = new TransactionPostedConsumer(db, inbox, NullLogger<TransactionPostedConsumer>.Instance);

        var t1 = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
        var t2 = t1.AddMinutes(1);
        var t3 = t1.AddMinutes(2);

        await accountConsumer.Consume(CreateConsumeContext(new AccountUpserted(
            AcctId: 20000000001L,
            Status: 'Y',
            CurrBal: 100.00m,
            CreditLimit: 1000.00m,
            GroupId: null)
        {
            OccurredAt = t1
        }));

        // Transaction newer than authoritative account snapshot -> updates CurrBal
        var txnEvt = new TransactionPosted(
            TranId: "0000000000000001",
            TypeCd: "01",
            CatCd: 1,
            Amt: 45.50m,
            CardNum: "4000123456789012",
            AcctId: 20000000001L,
            MerchantId: 123L,
            MerchantName: "Shop",
            MerchantCity: "SG",
            MerchantZip: "018956",
            OrigTs: t2)
        {
            OccurredAt = t2
        };

        await txnConsumer.Consume(CreateConsumeContext(txnEvt));
        // Duplicate delivery -> ignored by Inbox
        await txnConsumer.Consume(CreateConsumeContext(txnEvt));

        var proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(145.50m, proj.CurrBal);

        // Authoritative snapshot arrives at t3
        await accountConsumer.Consume(CreateConsumeContext(new AccountUpserted(
            AcctId: 20000000001L,
            Status: 'Y',
            CurrBal: 145.50m,
            CreditLimit: 1000.00m,
            GroupId: null)
        {
            OccurredAt = t3
        }));

        // Stale transaction (OccurredAt <= t3) with new EventId -> does not double-count
        var staleTxn = txnEvt with { EventId = Guid.NewGuid(), TranId = "0000000000000002", OccurredAt = t2 };
        await txnConsumer.Consume(CreateConsumeContext(staleTxn));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(145.50m, proj.CurrBal);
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
