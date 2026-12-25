using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Consumers;
using CardDemo.Payment.Api.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
    public async Task AccountUpsertedConsumer_InsertsUpdatesIgnoresOutOfOrderAndDeduplicates()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);

        var t1 = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
        var evt1 = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'y',
            CurrBal: 250.50m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1
        };

        await consumer.Consume(CreateConsumeContext(evt1));
        // Duplicate delivery with same EventId -> ignored by Inbox
        await consumer.Consume(CreateConsumeContext(evt1));

        var proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(10000000001L, proj.AcctId);
        Assert.Equal('Y', proj.Status);
        Assert.Equal(250.50m, proj.CurrBal);

        // Newer event updates projection
        var t2 = t1.AddMinutes(5);
        var evt2 = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'N',
            CurrBal: 400.75m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t2
        };
        await consumer.Consume(CreateConsumeContext(evt2));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Equal('N', proj.Status);
        Assert.Equal(400.75m, proj.CurrBal);

        // Out-of-order older event with new EventId must NOT revert projection
        var staleEvt = new AccountUpserted(
            AcctId: 10000000001L,
            Status: 'Y',
            CurrBal: 100.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1.AddMinutes(1)
        };
        await consumer.Consume(CreateConsumeContext(staleEvt));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Equal('N', proj.Status);
        Assert.Equal(400.75m, proj.CurrBal);
    }

    [Fact]
    public async Task TransactionPostedConsumer_UpdatesBalanceDeduplicatesAndSkipsStaleOrUnknown()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var acctConsumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);
        var txnConsumer = new TransactionPostedConsumer(db, inbox, NullLogger<TransactionPostedConsumer>.Instance);

        var t1 = new DateTimeOffset(2026, 12, 25, 11, 0, 0, TimeSpan.Zero);
        await acctConsumer.Consume(CreateConsumeContext(new AccountUpserted(
            AcctId: 20000000001L,
            Status: 'Y',
            CurrBal: 100.00m,
            CreditLimit: 1000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1
        }));

        // Transaction posted after account snapshot updates curr_bal
        var txn1 = new TransactionPosted(
            TranId: "0000000000000001",
            TypeCd: "01",
            CatCd: 1,
            Amt: 45.25m,
            CardNum: "4000123456789012",
            AcctId: 20000000001L,
            MerchantId: 1L,
            MerchantName: "Shop",
            MerchantCity: "SG",
            MerchantZip: "018956",
            OrigTs: t1.AddMinutes(1))
        {
            OccurredAt = t1.AddMinutes(1)
        };

        await txnConsumer.Consume(CreateConsumeContext(txn1));
        // Duplicate delivery -> ignored by Inbox
        await txnConsumer.Consume(CreateConsumeContext(txn1));

        var proj = await db.AccountProjections.SingleAsync(p => p.AcctId == 20000000001L);
        Assert.Equal(145.25m, proj.CurrBal);

        // Refund (negative amount) reduces curr_bal
        var refund = txn1 with
        {
            EventId = Guid.NewGuid(),
            TranId = "0000000000000002",
            Amt = -20.00m,
            OccurredAt = t1.AddMinutes(2)
        };
        await txnConsumer.Consume(CreateConsumeContext(refund));

        proj = await db.AccountProjections.SingleAsync(p => p.AcctId == 20000000001L);
        Assert.Equal(125.25m, proj.CurrBal);

        // Transaction older than authoritative account snapshot is ignored
        var staleTxn = txn1 with
        {
            EventId = Guid.NewGuid(),
            TranId = "0000000000000003",
            Amt = 99.00m,
            OccurredAt = t1.AddMinutes(-5)
        };
        await txnConsumer.Consume(CreateConsumeContext(staleTxn));

        proj = await db.AccountProjections.SingleAsync(p => p.AcctId == 20000000001L);
        Assert.Equal(125.25m, proj.CurrBal);

        // Unknown account projection is skipped gracefully without throwing
        var unknownAcctTxn = txn1 with
        {
            EventId = Guid.NewGuid(),
            TranId = "0000000000000004",
            AcctId = 99999999999L,
            OccurredAt = t1.AddMinutes(3)
        };
        await txnConsumer.Consume(CreateConsumeContext(unknownAcctTxn));

        Assert.Equal(1, await db.AccountProjections.CountAsync());
        Assert.True(await inbox.HasProcessedAsync(unknownAcctTxn.EventId));
    }

    [Fact]
    public async Task ConsumerEndpoints_UsePaymentPrefixedQueueNames()
    {
        await using var factory = new PaymentApiFactory();
        var formatter = factory.Services.GetRequiredService<IEndpointNameFormatter>();
        var accountEndpoint = factory.Services.GetRequiredService<IEndpointDefinition<AccountUpsertedConsumer>>();
        var transactionEndpoint = factory.Services.GetRequiredService<IEndpointDefinition<TransactionPostedConsumer>>();

        Assert.Equal("payment-account-upserted", accountEndpoint.GetEndpointName(formatter));
        Assert.Equal("payment-transaction-posted", transactionEndpoint.GetEndpointName(formatter));
    }

    [Fact]
    public async Task AccountUpsertedConsumer_PreservesPendingPaymentDeductionUntilConfirmed()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);
        var t1 = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

        // Seed account with an in-flight payment of 500.00
        db.AccountProjections.Add(new Payment.Api.Entities.AccountProjection
        {
            AcctId = 30000000001L,
            Status = 'Y',
            CurrBal = 0.00m,
            PendingPaymentTranId = "PAY0000000000001",
            PendingPaymentAmount = 500.00m,
            LastEventOccurredAt = t1
        });
        await db.SaveChangesAsync();

        // Unconfirmed snapshot from Account (e.g. concurrent +25.00 purchase before payment.billpaid is applied)
        await consumer.Consume(CreateConsumeContext(new AccountUpserted(
            AcctId: 30000000001L,
            Status: 'Y',
            CurrBal: 525.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1.AddSeconds(5)
        }));

        var proj = await db.AccountProjections.SingleAsync();
        Assert.Equal(25.00m, proj.CurrBal);
        Assert.Equal("PAY0000000000001", proj.PendingPaymentTranId);
        Assert.Equal(500.00m, proj.PendingPaymentAmount);

        // Out-of-order: a post-payment snapshot (t1 + 20s, CurrBal = 55.00) arrives before the confirmation (t1 + 10s, CurrBal = 25.00)
        await consumer.Consume(CreateConsumeContext(new AccountUpserted(
            AcctId: 30000000001L,
            Status: 'Y',
            CurrBal: 55.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1.AddSeconds(20)
        }));

        // Confirmation arrives with LastPaymentTranId matching PendingPaymentTranId
        await consumer.Consume(CreateConsumeContext(new AccountUpserted(
            AcctId: 30000000001L,
            Status: 'Y',
            CurrBal: 25.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1",
            LastPaymentTranId: "PAY0000000000001")
        {
            OccurredAt = t1.AddSeconds(10)
        }));

        proj = await db.AccountProjections.SingleAsync();
        Assert.Null(proj.PendingPaymentTranId);
        Assert.Equal(0.00m, proj.PendingPaymentAmount);
        Assert.Equal(55.00m, proj.CurrBal);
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
