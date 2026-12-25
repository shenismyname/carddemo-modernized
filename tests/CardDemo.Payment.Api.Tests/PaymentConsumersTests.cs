using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Consumers;
using CardDemo.Payment.Api.Data;
using CardDemo.Payment.Api.Entities;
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
    public async Task ConsumerEndpoints_UsePaymentPrefixedQueueNames()
    {
        await using var factory = new PaymentApiFactory();
        var formatter = factory.Services.GetRequiredService<IEndpointNameFormatter>();
        var accountEndpoint = factory.Services.GetRequiredService<IEndpointDefinition<AccountUpsertedConsumer>>();

        Assert.Equal("payment-account-upserted", accountEndpoint.GetEndpointName(formatter));
    }

    [Fact]
    public async Task AccountUpsertedConsumer_ConfirmsMatchingPendingPayment_AndStoresAuthoritativeSnapshot()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);
        var t1 = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

        // Seed authoritative account projection and a PENDING payment
        db.AccountProjections.Add(AccountProjection.FromEvent(new AccountUpserted(
            AcctId: 30000000001L,
            Status: 'Y',
            CurrBal: 500.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1
        }));
        db.Payments.Add(new Api.Entities.Payment
        {
            PaymentId = Guid.NewGuid(),
            AcctId = 30000000001L,
            Amount = 500.00m,
            TranId = "PAY0000000000001",
            Status = PaymentStatus.Pending,
            PaidTs = t1.AddSeconds(1)
        });
        await db.SaveChangesAsync();

        // Unconfirmed snapshot from Account (e.g. concurrent +25.00 purchase before payment.billpaid is applied)
        // stores authoritative balance in projection while payment remains PENDING (blocking re-billing with 409)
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
        var payment = await db.Payments.SingleAsync();
        Assert.Equal(525.00m, proj.CurrBal);
        Assert.Equal(PaymentStatus.Pending, payment.Status);

        // Out-of-order: a newer post-payment snapshot (t1 + 20s, CurrBal = 55.00) arrives before the confirmation (t1 + 10s, CurrBal = 25.00)
        await consumer.Consume(CreateConsumeContext(new AccountUpserted(
            AcctId: 30000000001L,
            Status: 'Y',
            CurrBal: 55.00m,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")
        {
            OccurredAt = t1.AddSeconds(20)
        }));

        // Confirmation arrives with LastPaymentTranId matching the pending payment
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
        payment = await db.Payments.SingleAsync();
        Assert.Equal(PaymentStatus.Confirmed, payment.Status);
        // Newer snapshot's authoritative balance is preserved (not reverted by the older confirmation)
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
