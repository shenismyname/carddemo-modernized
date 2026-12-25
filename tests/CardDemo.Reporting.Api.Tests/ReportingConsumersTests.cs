using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Consumers;
using CardDemo.Reporting.Api.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CardDemo.Reporting.Api.Tests;

public sealed class ReportingConsumersTests
{
    private static (ReportingDbContext Db, IInboxStore Inbox) CreateDeps()
    {
        var dbOptions = new DbContextOptionsBuilder<ReportingDbContext>()
            .UseInMemoryDatabase($"reporting-consumer-tests-{Guid.NewGuid():N}")
            .Options;
        var db = new ReportingDbContext(dbOptions);
        var inbox = new EfInboxStore<ReportingDbContext>(db);
        return (db, inbox);
    }

    [Fact]
    public async Task IdentityUserConsumers_CreateUpdateDeleteAndDeduplicate()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var createdConsumer = new IdentityUserCreatedConsumer(db, inbox, NullLogger<IdentityUserCreatedConsumer>.Instance);
        var updatedConsumer = new IdentityUserUpdatedConsumer(db, inbox, NullLogger<IdentityUserUpdatedConsumer>.Instance);
        var deletedConsumer = new IdentityUserDeletedConsumer(db, inbox, NullLogger<IdentityUserDeletedConsumer>.Instance);

        var createdEvt = new IdentityUserCreated("user0001", "Jane", "Doe", 'u');
        await createdConsumer.Consume(CreateConsumeContext(createdEvt));
        await createdConsumer.Consume(CreateConsumeContext(createdEvt));

        var user = await db.DimUsers.SingleAsync();
        Assert.Equal("USER0001", user.UserId);
        Assert.Equal("Jane", user.FirstName);
        Assert.Equal("Doe", user.LastName);
        Assert.Equal('U', user.UserType);
        Assert.False(user.IsDeleted);
        Assert.Equal(1, await db.InboxMessages.CountAsync());

        var updatedEvt = new IdentityUserUpdated("USER0001", "Janet", "Smith", 'A');
        await updatedConsumer.Consume(CreateConsumeContext(updatedEvt));
        // Redelivering old createdEvt must be ignored by inbox
        await createdConsumer.Consume(CreateConsumeContext(createdEvt));

        user = await db.DimUsers.SingleAsync();
        Assert.Equal("Janet", user.FirstName);
        Assert.Equal("Smith", user.LastName);
        Assert.Equal('A', user.UserType);

        var deletedEvt = new IdentityUserDeleted("USER0001");
        await deletedConsumer.Consume(CreateConsumeContext(deletedEvt));
        await deletedConsumer.Consume(CreateConsumeContext(deletedEvt));

        user = await db.DimUsers.SingleAsync();
        Assert.True(user.IsDeleted);
        Assert.Equal(3, await db.InboxMessages.CountAsync());

        // Out-of-order older IdentityUserCreated must NOT resurrect a deleted user
        var lateCreatedEvt = new IdentityUserCreated("USER0002", "Late", "User", 'U')
        {
            OccurredAt = new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero)
        };
        var earlierDeliveredDeleteEvt = new IdentityUserDeleted("USER0002")
        {
            OccurredAt = new DateTimeOffset(2026, 6, 1, 11, 0, 0, TimeSpan.Zero)
        };

        await deletedConsumer.Consume(CreateConsumeContext(earlierDeliveredDeleteEvt));
        await createdConsumer.Consume(CreateConsumeContext(lateCreatedEvt));

        var deletedUser = await db.DimUsers.SingleAsync(u => u.UserId == "USER0002");
        Assert.True(deletedUser.IsDeleted);
        Assert.Equal(earlierDeliveredDeleteEvt.OccurredAt, deletedUser.UpdatedAt);

        // Newer update on a recreated user arriving before create clears IsDeleted
        var recreatedUpdateEvt = new IdentityUserUpdated("USER0002", "Recreated", "User", 'U')
        {
            OccurredAt = new DateTimeOffset(2026, 6, 1, 13, 0, 0, TimeSpan.Zero)
        };
        var recreatedCreateEvt = new IdentityUserCreated("USER0002", "Recreated", "Init", 'U')
        {
            OccurredAt = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero)
        };

        await updatedConsumer.Consume(CreateConsumeContext(recreatedUpdateEvt));
        await createdConsumer.Consume(CreateConsumeContext(recreatedCreateEvt));

        var recreatedUser = await db.DimUsers.SingleAsync(u => u.UserId == "USER0002");
        Assert.False(recreatedUser.IsDeleted);
        Assert.Equal("User", recreatedUser.LastName);
    }

    [Fact]
    public async Task AccountCustomerUpsertedConsumer_InsertsUpdatesAndDeduplicates()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountCustomerUpsertedConsumer(db, inbox, NullLogger<AccountCustomerUpsertedConsumer>.Instance);

        var evt1 = new AccountCustomerUpserted(
            CustId: 100000001L,
            FirstName: "Alice",
            MiddleName: "M",
            LastName: "Carter",
            AddrLine1: "100 Main St",
            AddrLine2: null,
            AddrLine3: null,
            StateCd: "NY",
            CountryCd: "USA",
            Zip: "10001",
            SsnMasked: "***-**-1234",
            FicoScore: 760);

        await consumer.Consume(CreateConsumeContext(evt1));
        await consumer.Consume(CreateConsumeContext(evt1));

        var cust = await db.DimCustomers.SingleAsync();
        Assert.Equal(100000001L, cust.CustId);
        Assert.Equal("Alice", cust.FirstName);
        Assert.Equal(760, cust.FicoScore);

        var evt2 = evt1 with { EventId = Guid.NewGuid(), LastName = "Chen", FicoScore = 790 };
        await consumer.Consume(CreateConsumeContext(evt2));
        // Redeliver evt1 -> ignored
        await consumer.Consume(CreateConsumeContext(evt1));

        cust = await db.DimCustomers.SingleAsync();
        Assert.Equal("Chen", cust.LastName);
        Assert.Equal(790, cust.FicoScore);
        Assert.Equal(2, await db.InboxMessages.CountAsync());
    }

    [Fact]
    public async Task AccountUpsertedConsumer_InsertsUpdatesAndDeduplicates()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new AccountUpsertedConsumer(db, inbox, NullLogger<AccountUpsertedConsumer>.Instance);

        var evt1 = new AccountUpserted(10000000001L, 'y', 250.50m, 5000.00m, "GRP01");
        await consumer.Consume(CreateConsumeContext(evt1));
        await consumer.Consume(CreateConsumeContext(evt1));

        var acct = await db.DimAccounts.SingleAsync();
        Assert.Equal(10000000001L, acct.AcctId);
        Assert.Equal('Y', acct.ActiveStatus);
        Assert.Equal(250.50m, acct.CurrBal);
        Assert.Equal(5000.00m, acct.CreditLimit);
        Assert.Equal("GRP01", acct.GroupId);

        var evt2 = evt1 with { EventId = Guid.NewGuid(), CurrBal = 400.00m, Status = 'N' };
        await consumer.Consume(CreateConsumeContext(evt2));
        await consumer.Consume(CreateConsumeContext(evt1));

        acct = await db.DimAccounts.SingleAsync();
        Assert.Equal('N', acct.ActiveStatus);
        Assert.Equal(400.00m, acct.CurrBal);
    }

    [Fact]
    public async Task CardAndXrefConsumers_UpsertPreserveFieldsBackfillFactsAndDeduplicate()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var cardConsumer = new CardUpsertedConsumer(db, inbox, NullLogger<CardUpsertedConsumer>.Instance);
        var xrefConsumer = new CardXrefUpsertedConsumer(db, inbox, NullLogger<CardXrefUpsertedConsumer>.Instance);
        var tranConsumer = new TransactionPostedConsumer(db, inbox, NullLogger<TransactionPostedConsumer>.Instance);

        var cardEvt = new CardUpserted("4000123456789012", 10000000001L, "ALICE CARTER", new DateOnly(2028, 12, 31), 'Y');
        await cardConsumer.Consume(CreateConsumeContext(cardEvt));
        await cardConsumer.Consume(CreateConsumeContext(cardEvt));

        // Transaction arrives before xref -> CustId initially null
        var tranEvt = new TransactionPosted(
            TranId: "0000000000000001",
            TypeCd: "01",
            CatCd: 1,
            Amt: 99.95m,
            CardNum: "4000123456789012",
            AcctId: 10000000001L,
            MerchantId: 5001L,
            MerchantName: "ACME STORE",
            MerchantCity: "NEW YORK",
            MerchantZip: "10001",
            OrigTs: new DateTimeOffset(2026, 6, 10, 14, 0, 0, TimeSpan.Zero));
        await tranConsumer.Consume(CreateConsumeContext(tranEvt));

        var factBeforeXref = await db.FactTransactions.SingleAsync();
        Assert.Null(factBeforeXref.CustId);

        // Xref arrives -> enriches DimCard and backfills FactTransaction.CustId
        var xrefEvt = new CardXrefUpserted("4000123456789012", CustId: 100000001L, AcctId: 10000000001L);
        await xrefConsumer.Consume(CreateConsumeContext(xrefEvt));
        await xrefConsumer.Consume(CreateConsumeContext(xrefEvt));

        var card = await db.DimCards.SingleAsync();
        Assert.Equal(100000001L, card.CustId);
        Assert.Equal("ALICE CARTER", card.EmbossedName);

        var factAfterXref = await db.FactTransactions.SingleAsync();
        Assert.Equal(100000001L, factAfterXref.CustId);

        // Subsequent CardUpserted on same account preserves CustId
        var cardUpdateEvt = cardEvt with { EventId = Guid.NewGuid(), Status = 'N' };
        await cardConsumer.Consume(CreateConsumeContext(cardUpdateEvt));

        card = await db.DimCards.SingleAsync();
        Assert.Equal('N', card.ActiveStatus);
        Assert.Equal(100000001L, card.CustId);

        // Recreating/re-assigning card on a different account clears stale CustId
        var reassignedCardEvt = cardEvt with { EventId = Guid.NewGuid(), AcctId = 10000000099L, Status = 'Y' };
        await cardConsumer.Consume(CreateConsumeContext(reassignedCardEvt));

        card = await db.DimCards.SingleAsync();
        Assert.Equal(10000000099L, card.AcctId);
        Assert.Null(card.CustId);
    }

    [Fact]
    public async Task TransactionPostedAndPaymentBillPaidConsumers_PopulateFactTransactionsAndDeduplicate()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var xrefConsumer = new CardXrefUpsertedConsumer(db, inbox, NullLogger<CardXrefUpsertedConsumer>.Instance);
        var tranConsumer = new TransactionPostedConsumer(db, inbox, NullLogger<TransactionPostedConsumer>.Instance);
        var paymentConsumer = new PaymentBillPaidConsumer(db, inbox, NullLogger<PaymentBillPaidConsumer>.Instance);

        await xrefConsumer.Consume(CreateConsumeContext(new CardXrefUpserted("4000111122223333", 200000001L, 20000000001L)));

        var tranEvt = new TransactionPosted(
            TranId: "0000000000000010",
            TypeCd: "01",
            CatCd: 1,
            Amt: 145.25m,
            CardNum: "4000111122223333",
            AcctId: 20000000001L,
            MerchantId: 777L,
            MerchantName: "COFFEE SHOP",
            MerchantCity: "AUSTIN",
            MerchantZip: "78701",
            OrigTs: new DateTimeOffset(2026, 6, 12, 9, 30, 0, TimeSpan.Zero));

        await tranConsumer.Consume(CreateConsumeContext(tranEvt));
        await tranConsumer.Consume(CreateConsumeContext(tranEvt));

        var payEvt = new PaymentBillPaid(
            AcctId: 20000000001L,
            Amount: 145.25m,
            TranId: "0000000000000011",
            PaidTs: new DateTimeOffset(2026, 6, 14, 16, 0, 0, TimeSpan.Zero));

        await paymentConsumer.Consume(CreateConsumeContext(payEvt));
        await paymentConsumer.Consume(CreateConsumeContext(payEvt));

        var facts = await db.FactTransactions.OrderBy(f => f.TranId).ToListAsync();
        Assert.Equal(2, facts.Count);

        Assert.Equal("0000000000000010", facts[0].TranId);
        Assert.Equal("01", facts[0].TypeCd);
        Assert.Equal(200000001L, facts[0].CustId);
        Assert.Equal("transaction.posted", facts[0].EventSource);

        Assert.Equal("0000000000000011", facts[1].TranId);
        Assert.Equal("02", facts[1].TypeCd);
        Assert.Equal(2, facts[1].CatCd);
        Assert.Equal(145.25m, facts[1].Amt);
        Assert.Equal("4000111122223333", facts[1].CardNum);
        Assert.Equal(200000001L, facts[1].CustId);
        Assert.Equal("payment.billpaid", facts[1].EventSource);
    }

    [Fact]
    public async Task BatchPostingCompletedConsumer_RecordsRunAndDeduplicates()
    {
        var (db, inbox) = CreateDeps();
        await using var _ = db;

        var consumer = new BatchPostingCompletedConsumer(db, inbox, NullLogger<BatchPostingCompletedConsumer>.Instance);

        var evt = new BatchPostingCompleted(new DateOnly(2026, 6, 15), TranCount: 42, RejectedCount: 3);
        await consumer.Consume(CreateConsumeContext(evt));
        await consumer.Consume(CreateConsumeContext(evt));

        var run = await db.BatchPostingRuns.SingleAsync();
        Assert.Equal(evt.EventId, run.EventId);
        Assert.Equal(new DateOnly(2026, 6, 15), run.RunDate);
        Assert.Equal(42, run.TranCount);
        Assert.Equal(3, run.RejectedCount);
        Assert.Equal(1, await db.InboxMessages.CountAsync());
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
