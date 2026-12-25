using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Consumers;
using CardDemo.Transaction.Api.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CardDemo.Transaction.Api.Tests;

public sealed class TransactionConsumersTests
{
    private static (TransactionDbContext Db, IInboxStore Inbox) CreateDeps()
    {
        var dbOptions = new DbContextOptionsBuilder<TransactionDbContext>()
            .UseInMemoryDatabase($"txn-consumer-tests-{Guid.NewGuid():N}")
            .Options;
        var db = new TransactionDbContext(dbOptions);
        var inbox = new EfInboxStore<TransactionDbContext>(db);
        return (db, inbox);
    }

    [Fact]
    public async Task CardUpsertedConsumer_InsertsUpdatesPreservingCustIdAndDeduplicates()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var cardConsumer = new CardUpsertedConsumer(db, inbox, NullLogger<CardUpsertedConsumer>.Instance);
        var xrefConsumer = new CardXrefUpsertedConsumer(db, inbox, NullLogger<CardXrefUpsertedConsumer>.Instance);

        var cardEvt = new CardUpserted(
            CardNum: "4000123456789012",
            AcctId: 10000000001L,
            EmbossedName: "JANE DOE",
            ExpDate: new DateOnly(2028, 12, 31),
            Status: 'Y');

        await cardConsumer.Consume(CreateConsumeContext(cardEvt));
        // Duplicate delivery with same EventId -> ignored by Inbox
        await cardConsumer.Consume(CreateConsumeContext(cardEvt));

        var proj = await db.CardProjections.SingleAsync();
        Assert.Equal("4000123456789012", proj.CardNum);
        Assert.Equal(10000000001L, proj.AcctId);
        Assert.Equal(0L, proj.CustId);

        // Xref event enriches CustId
        var xrefEvt = new CardXrefUpserted("4000123456789012", CustId: 100000001L, AcctId: 10000000001L);
        await xrefConsumer.Consume(CreateConsumeContext(xrefEvt));

        proj = await db.CardProjections.SingleAsync();
        Assert.Equal(100000001L, proj.CustId);

        // Subsequent CardUpserted updates AcctId without wiping CustId
        var cardUpdateEvt = cardEvt with { EventId = Guid.NewGuid(), AcctId = 10000000002L };
        await cardConsumer.Consume(CreateConsumeContext(cardUpdateEvt));

        proj = await db.CardProjections.SingleAsync();
        Assert.Equal(10000000002L, proj.AcctId);
        Assert.Equal(100000001L, proj.CustId);

        // Redelivering original cardEvt must NOT revert AcctId because its EventId is already in inbox
        await cardConsumer.Consume(CreateConsumeContext(cardEvt));
        proj = await db.CardProjections.SingleAsync();
        Assert.Equal(10000000002L, proj.AcctId);
    }

    [Fact]
    public async Task CardXrefUpsertedConsumer_InsertsUpdatesAndDeduplicates()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new CardXrefUpsertedConsumer(db, inbox, NullLogger<CardXrefUpsertedConsumer>.Instance);

        var xref1 = new CardXrefUpserted("4000999988887777", CustId: 200000001L, AcctId: 20000000001L);
        await consumer.Consume(CreateConsumeContext(xref1));

        var proj = await db.CardProjections.SingleAsync();
        Assert.Equal("4000999988887777", proj.CardNum);
        Assert.Equal(200000001L, proj.CustId);
        Assert.Equal(20000000001L, proj.AcctId);

        // Update with new EventId
        var xref2 = new CardXrefUpserted("4000999988887777", CustId: 200000002L, AcctId: 20000000002L);
        await consumer.Consume(CreateConsumeContext(xref2));

        proj = await db.CardProjections.SingleAsync();
        Assert.Equal(200000002L, proj.CustId);
        Assert.Equal(20000000002L, proj.AcctId);

        // Redeliver xref1 -> deduplicated by Inbox, does not overwrite
        await consumer.Consume(CreateConsumeContext(xref1));
        proj = await db.CardProjections.SingleAsync();
        Assert.Equal(200000002L, proj.CustId);
        Assert.Equal(20000000002L, proj.AcctId);
    }

    [Fact]
    public async Task AccountUpsertedConsumer_InsertsUpdatesIgnoresOutOfOrderAndDeduplicates()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);

        var t1 = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var t2 = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        var evt1 = new AccountUpserted(10000000001L, 'Y', 250.00m, 5000.00m, "A000000000")
        {
            OccurredAt = t2
        };

        await consumer.Consume(CreateConsumeContext(evt1));
        // Duplicate EventId -> skipped by Inbox
        await consumer.Consume(CreateConsumeContext(evt1));

        var proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(10000000001L, proj.AcctId);
        Assert.Equal('Y', proj.Status);
        Assert.Equal(250.00m, proj.CurrBal);
        Assert.Equal(5000.00m, proj.CreditLimit);
        Assert.Equal("A000000000", proj.GroupId);

        // Older event with new EventId -> ignored due to out-of-order timestamp
        var olderEvt = new AccountUpserted(10000000001L, 'N', 100.00m, 1000.00m, "ZEROAPR")
        {
            OccurredAt = t1
        };
        await consumer.Consume(CreateConsumeContext(olderEvt));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Equal('Y', proj.Status);
        Assert.Equal(250.00m, proj.CurrBal);
        Assert.Equal("A000000000", proj.GroupId);

        // Newer event -> applied
        var newerEvt = new AccountUpserted(10000000001L, 'Y', 400.00m, 6000.00m, "DEFAULT")
        {
            OccurredAt = t2.AddHours(1)
        };
        await consumer.Consume(CreateConsumeContext(newerEvt));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(400.00m, proj.CurrBal);
        Assert.Equal(6000.00m, proj.CreditLimit);
        Assert.Equal("DEFAULT", proj.GroupId);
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
