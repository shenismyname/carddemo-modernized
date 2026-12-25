using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.Card.Api.Data;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Entities;
using CardDemo.Payment.Api.Data;
using CardDemo.Reporting.Api.Data;
using CardDemo.Seed;
using CardDemo.Seed.Seeders;
using CardDemo.Transaction.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CardDemo.Seed.Tests;

public sealed class SeedDataTests
{
    private sealed class SeedTestFixture : IDisposable
    {
        public IdentityDbContext IdentityDb { get; }
        public AccountDbContext AccountDb { get; }
        public CardDbContext CardDb { get; }
        public TransactionDbContext TransactionDb { get; }
        public PaymentDbContext PaymentDb { get; }
        public ReportingDbContext ReportingDb { get; }
        public IPasswordHasher<User> PasswordHasher { get; } = new PasswordHasher<User>();
        public SeedOrchestrator Orchestrator { get; }

        public SeedTestFixture()
        {
            var suffix = Guid.NewGuid().ToString("N");
            IdentityDb = new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>()
                .UseInMemoryDatabase($"seed_identity_{suffix}").Options);
            AccountDb = new AccountDbContext(new DbContextOptionsBuilder<AccountDbContext>()
                .UseInMemoryDatabase($"seed_account_{suffix}").Options);
            CardDb = new CardDbContext(new DbContextOptionsBuilder<CardDbContext>()
                .UseInMemoryDatabase($"seed_card_{suffix}").Options);
            TransactionDb = new TransactionDbContext(new DbContextOptionsBuilder<TransactionDbContext>()
                .UseInMemoryDatabase($"seed_transaction_{suffix}").Options);
            PaymentDb = new PaymentDbContext(new DbContextOptionsBuilder<PaymentDbContext>()
                .UseInMemoryDatabase($"seed_payment_{suffix}").Options);
            ReportingDb = new ReportingDbContext(new DbContextOptionsBuilder<ReportingDbContext>()
                .UseInMemoryDatabase($"seed_reporting_{suffix}").Options);

            IServiceSeeder[] seeders =
            [
                new IdentitySeeder(IdentityDb, PasswordHasher),
                new AccountSeeder(AccountDb),
                new CardSeeder(CardDb),
                new TransactionSeeder(TransactionDb),
                new PaymentSeeder(PaymentDb),
                new ReportingSeeder(ReportingDb)
            ];

            Orchestrator = new SeedOrchestrator(seeders, NullLogger<SeedOrchestrator>.Instance);
        }

        public void Dispose()
        {
            IdentityDb.Dispose();
            AccountDb.Dispose();
            CardDb.Dispose();
            TransactionDb.Dispose();
            PaymentDb.Dispose();
            ReportingDb.Dispose();
        }
    }

    [Fact]
    public async Task SeedData_WhenDisabled_PerformsNoWrites()
    {
        using var fixture = new SeedTestFixture();
        var options = new SeedDataOptions { Enabled = false };

        var report = await fixture.Orchestrator.RunAsync(options, "Development");

        Assert.False(report.Executed);
        Assert.Empty(report.Results);
        Assert.Equal(0, await fixture.IdentityDb.Users.CountAsync());
        Assert.Equal(0, await fixture.AccountDb.Accounts.CountAsync());
        Assert.Equal(0, await fixture.CardDb.Cards.CountAsync());
        Assert.Equal(0, await fixture.TransactionDb.Transactions.CountAsync());
        Assert.Equal(0, await fixture.PaymentDb.Payments.CountAsync());
        Assert.Equal(0, await fixture.ReportingDb.DimAccounts.CountAsync());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("production")]
    [InlineData("PRODUCTION")]
    public async Task SeedData_InProductionEnvironment_IsBlockedEvenWhenEnabled(string envName)
    {
        using var fixture = new SeedTestFixture();
        var options = new SeedDataOptions { Enabled = true };

        Assert.False(options.IsAllowedInEnvironment(envName));

        var report = await fixture.Orchestrator.RunAsync(options, envName);

        Assert.False(report.Executed);
        Assert.Contains("Production", report.SkipReason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await fixture.IdentityDb.Users.CountAsync());
        Assert.Equal(0, await fixture.AccountDb.Customers.CountAsync());
        Assert.Equal(0, await fixture.TransactionDb.DisclosureGroups.CountAsync());
    }

    [Fact]
    public async Task SeedData_WhenEnabled_PopulatesAllSixDatabasesWithRealisticData()
    {
        using var fixture = new SeedTestFixture();
        var dataset = SeedDataset.CreateDefault();
        var options = new SeedDataOptions
        {
            Enabled = true,
            ProjectionMode = SeedProjectionMode.Direct,
            DefaultUserPassword = "LocalDevPassword!1"
        };

        var report = await fixture.Orchestrator.RunAsync(options, "Development", dataset);

        Assert.True(report.Executed);
        Assert.True(report.AllCountsVerified);
        Assert.Equal(6, report.Results.Count);

        Assert.Equal(dataset.Users.Count, await fixture.IdentityDb.Users.CountAsync());
        Assert.Equal(dataset.Customers.Count, await fixture.AccountDb.Customers.CountAsync());
        Assert.Equal(dataset.Accounts.Count, await fixture.AccountDb.Accounts.CountAsync());
        Assert.Equal(dataset.Cards.Count, await fixture.CardDb.Cards.CountAsync());
        Assert.Equal(dataset.CardXrefs.Count, await fixture.CardDb.CardXrefs.CountAsync());
        Assert.Equal(dataset.TranTypes.Count, await fixture.TransactionDb.TranTypes.CountAsync());
        Assert.Equal(dataset.TranCategories.Count, await fixture.TransactionDb.TranCategories.CountAsync());
        Assert.Equal(dataset.DisclosureGroups.Count, await fixture.TransactionDb.DisclosureGroups.CountAsync());
        Assert.Equal(dataset.Transactions.Count, await fixture.TransactionDb.Transactions.CountAsync());
        Assert.Equal(dataset.TranCatBalances.Count, await fixture.TransactionDb.TranCatBalances.CountAsync());
        Assert.Equal(dataset.Payments.Count, await fixture.PaymentDb.Payments.CountAsync());

        // Compliant ASP.NET Core Identity password hashing for seeded users
        var admin = await fixture.IdentityDb.Users.SingleAsync(u => u.UserId == "ADMIN001");
        Assert.NotEqual(options.DefaultUserPassword, admin.PasswordHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            fixture.PasswordHasher.VerifyHashedPassword(admin, admin.PasswordHash, options.DefaultUserPassword));

        // Realistic edge cases: negative account balance, negative transaction amounts, negative category balance
        Assert.True(await fixture.AccountDb.Accounts.AnyAsync(a => a.CurrBal < 0m));
        Assert.True(await fixture.TransactionDb.Transactions.AnyAsync(t => t.Amt < 0m));
        Assert.True(await fixture.TransactionDb.TranCatBalances.AnyAsync(b => b.Balance < 0m));
        Assert.True(await fixture.TransactionDb.DisclosureGroups.AnyAsync(d => d.AcctGroupId == "DEFAULT" && d.InterestRate > 0m));
    }

    [Fact]
    public async Task SeedData_DirectMode_PopulatesProjectionsAndReportingReadModelsConsistently()
    {
        using var fixture = new SeedTestFixture();
        var dataset = SeedDataset.CreateDefault();
        var options = new SeedDataOptions
        {
            Enabled = true,
            ProjectionMode = SeedProjectionMode.Direct,
            DefaultUserPassword = "LocalDevPassword!1"
        };

        var report = await fixture.Orchestrator.RunAsync(options, "Development", dataset);
        Assert.True(report.Executed);

        // Card.account_projection matches Account.accounts
        var accounts = await fixture.AccountDb.Accounts.AsNoTracking().OrderBy(a => a.AcctId).ToListAsync();
        var cardAcctProjections = await fixture.CardDb.AccountProjections.AsNoTracking().OrderBy(a => a.AcctId).ToListAsync();
        Assert.Equal(accounts.Count, cardAcctProjections.Count);
        for (var i = 0; i < accounts.Count; i++)
        {
            Assert.Equal(accounts[i].AcctId, cardAcctProjections[i].AcctId);
            Assert.Equal(accounts[i].ActiveStatus, cardAcctProjections[i].Status);
            Assert.Equal(accounts[i].GroupId, cardAcctProjections[i].GroupId);
        }

        // Payment.account_projection matches Account.accounts
        var paymentAcctProjections = await fixture.PaymentDb.AccountProjections.AsNoTracking().OrderBy(a => a.AcctId).ToListAsync();
        Assert.Equal(accounts.Count, paymentAcctProjections.Count);
        for (var i = 0; i < accounts.Count; i++)
        {
            Assert.Equal(accounts[i].AcctId, paymentAcctProjections[i].AcctId);
            Assert.Equal(accounts[i].ActiveStatus, paymentAcctProjections[i].Status);
            Assert.Equal(accounts[i].CurrBal, paymentAcctProjections[i].CurrBal);
        }

        // Transaction.card_projection matches Card.card_xref
        var xrefs = await fixture.CardDb.CardXrefs.AsNoTracking().OrderBy(x => x.CardNum).ToListAsync();
        var cardProjections = await fixture.TransactionDb.CardProjections.AsNoTracking().OrderBy(c => c.CardNum).ToListAsync();
        Assert.Equal(xrefs.Count, cardProjections.Count);
        for (var i = 0; i < xrefs.Count; i++)
        {
            Assert.Equal(xrefs[i].CardNum, cardProjections[i].CardNum);
            Assert.Equal(xrefs[i].AcctId, cardProjections[i].AcctId);
            Assert.Equal(xrefs[i].CustId, cardProjections[i].CustId);
        }

        // Reporting dim_user matches Identity.users
        var users = await fixture.IdentityDb.Users.AsNoTracking().OrderBy(u => u.UserId).ToListAsync();
        var dimUsers = await fixture.ReportingDb.DimUsers.AsNoTracking().OrderBy(u => u.UserId).ToListAsync();
        Assert.Equal(users.Count, dimUsers.Count);
        for (var i = 0; i < users.Count; i++)
        {
            Assert.Equal(users[i].UserId, dimUsers[i].UserId);
            Assert.Equal(users[i].FirstName, dimUsers[i].FirstName);
            Assert.Equal(users[i].LastName, dimUsers[i].LastName);
            Assert.Equal(users[i].UserType, dimUsers[i].UserType);
            Assert.False(dimUsers[i].IsDeleted);
        }

        // Reporting dim_customer matches Account.customers (with masked SSN)
        var customers = await fixture.AccountDb.Customers.AsNoTracking().OrderBy(c => c.CustId).ToListAsync();
        var dimCustomers = await fixture.ReportingDb.DimCustomers.AsNoTracking().OrderBy(c => c.CustId).ToListAsync();
        Assert.Equal(customers.Count, dimCustomers.Count);
        for (var i = 0; i < customers.Count; i++)
        {
            Assert.Equal(customers[i].CustId, dimCustomers[i].CustId);
            Assert.Equal(customers[i].FirstName, dimCustomers[i].FirstName);
            Assert.Equal(customers[i].LastName, dimCustomers[i].LastName);
            Assert.Equal(SsnMasker.Mask(customers[i].Ssn), dimCustomers[i].SsnMasked);
            Assert.Equal(customers[i].FicoScore, dimCustomers[i].FicoScore);
        }

        // Reporting dim_account matches Account.accounts
        var dimAccounts = await fixture.ReportingDb.DimAccounts.AsNoTracking().OrderBy(a => a.AcctId).ToListAsync();
        Assert.Equal(accounts.Count, dimAccounts.Count);
        for (var i = 0; i < accounts.Count; i++)
        {
            Assert.Equal(accounts[i].AcctId, dimAccounts[i].AcctId);
            Assert.Equal(accounts[i].CurrBal, dimAccounts[i].CurrBal);
            Assert.Equal(accounts[i].CreditLimit, dimAccounts[i].CreditLimit);
            Assert.Equal(accounts[i].GroupId, dimAccounts[i].GroupId);
        }

        // Reporting dim_card matches Card.cards + Card.card_xref
        var cards = await fixture.CardDb.Cards.AsNoTracking().OrderBy(c => c.CardNum).ToListAsync();
        var dimCards = await fixture.ReportingDb.DimCards.AsNoTracking().OrderBy(c => c.CardNum).ToListAsync();
        Assert.Equal(cards.Count, dimCards.Count);
        for (var i = 0; i < cards.Count; i++)
        {
            Assert.Equal(cards[i].CardNum, dimCards[i].CardNum);
            Assert.Equal(cards[i].AcctId, dimCards[i].AcctId);
            Assert.Equal(xrefs[i].CustId, dimCards[i].CustId);
            Assert.Equal(cards[i].EmbossedName, dimCards[i].EmbossedName);
            Assert.Equal(cards[i].ActiveStatus, dimCards[i].ActiveStatus);
        }

        // Reporting fact_transactions covers both transactions and confirmed payments
        var facts = await fixture.ReportingDb.FactTransactions.AsNoTracking().ToListAsync();
        Assert.Equal(dataset.Transactions.Count + dataset.Payments.Count, facts.Count);
        Assert.Equal(dataset.Transactions.Count, facts.Count(f => f.EventSource == "transaction.posted"));
        Assert.Equal(dataset.Payments.Count, facts.Count(f => f.EventSource == "payment.billpaid"));
        Assert.All(facts, f => Assert.NotNull(f.CustId));
    }

    [Fact]
    public async Task SeedData_WhenEnabledWithoutPassword_ThrowsInvalidOperationException()
    {
        using var fixture = new SeedTestFixture();
        var options = new SeedDataOptions { Enabled = true, DefaultUserPassword = null };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Orchestrator.RunAsync(options, "Development"));
    }

    [Fact]
    public void ResolveEffectiveEnvironmentName_WhenEitherEnvVarIsProduction_ReturnsProduction()
    {
        Assert.Equal(
            "Production",
            SeedDataOptions.ResolveEffectiveEnvironmentName("Development", "Production", "Development"));
        Assert.Equal(
            "Production",
            SeedDataOptions.ResolveEffectiveEnvironmentName("Development", "Development", "Production"));
        Assert.Equal(
            "Development",
            SeedDataOptions.ResolveEffectiveEnvironmentName("Development", "Development", "Development"));
    }

    [Fact]
    public async Task SeedData_WhenRunTwice_IsIdempotentWithUnchangedRowCounts()
    {
        using var fixture = new SeedTestFixture();
        var dataset = SeedDataset.CreateDefault();
        var options = new SeedDataOptions
        {
            Enabled = true,
            ProjectionMode = SeedProjectionMode.Direct,
            DefaultUserPassword = "LocalDevPassword!1"
        };

        var firstRun = await fixture.Orchestrator.RunAsync(options, "Development", dataset);
        var secondRun = await fixture.Orchestrator.RunAsync(options, "Development", dataset);

        Assert.True(firstRun.Executed);
        Assert.True(secondRun.Executed);
        Assert.True(secondRun.AllCountsVerified);

        for (var i = 0; i < firstRun.Results.Count; i++)
        {
            Assert.Equal(firstRun.Results[i].ServiceName, secondRun.Results[i].ServiceName);
            Assert.Equal(firstRun.Results[i].ActualCounts, secondRun.Results[i].ActualCounts);
        }
    }

    [Fact]
    public async Task SeedData_WhenReRunAfterLiveMutations_PreservesDemotionsBalancesTransactionsAndPaymentRefs()
    {
        using var fixture = new SeedTestFixture();
        var dataset = SeedDataset.CreateDefault();
        var options = new SeedDataOptions
        {
            Enabled = true,
            ProjectionMode = SeedProjectionMode.Direct,
            DefaultUserPassword = "LocalDevPassword!1"
        };

        // Pre-populate an API payment reusing a seeded TranId with a different PaymentId
        var seededPayment = dataset.Payments[0];
        fixture.PaymentDb.Payments.Add(new Payment.Api.Entities.Payment
        {
            PaymentId = Guid.NewGuid(),
            AcctId = seededPayment.AcctId,
            Amount = 99.99m,
            TranId = seededPayment.TranId,
            Status = "COMPLETED",
            PaidTs = dataset.SeedTimestamp.AddDays(1)
        });
        await fixture.PaymentDb.SaveChangesAsync();

        await fixture.Orchestrator.RunAsync(options, "Development", dataset);

        // Simulate live operational changes after initial seed
        var admin = await fixture.IdentityDb.Users.SingleAsync(u => u.UserId == "ADMIN001");
        admin.UserType = 'U';
        await fixture.IdentityDb.SaveChangesAsync();

        var account = await fixture.AccountDb.Accounts.SingleAsync(a => a.AcctId == dataset.Accounts[0].AcctId);
        account.CurrBal = 0m;
        await fixture.AccountDb.SaveChangesAsync();

        var postedTx = await fixture.TransactionDb.Transactions.SingleAsync(t => t.TranId == dataset.Transactions[0].TranId);
        postedTx.Amt = 777.77m;
        await fixture.TransactionDb.SaveChangesAsync();

        // Re-run seeder
        await fixture.Orchestrator.RunAsync(options, "Development", dataset);

        Assert.Equal('U', (await fixture.IdentityDb.Users.AsNoTracking().SingleAsync(u => u.UserId == "ADMIN001")).UserType);
        Assert.Equal(0m, (await fixture.AccountDb.Accounts.AsNoTracking().SingleAsync(a => a.AcctId == dataset.Accounts[0].AcctId)).CurrBal);
        Assert.Equal(777.77m, (await fixture.TransactionDb.Transactions.AsNoTracking().SingleAsync(t => t.TranId == dataset.Transactions[0].TranId)).Amt);
        Assert.Equal(1, await fixture.PaymentDb.Payments.AsNoTracking().CountAsync(p => p.TranId == seededPayment.TranId));
    }

    [Fact]
    public async Task SeedData_OutboxMode_EnqueuesContractEventsIdempotently()
    {
        using var fixture = new SeedTestFixture();
        var dataset = SeedDataset.CreateDefault();
        var options = new SeedDataOptions
        {
            Enabled = true,
            ProjectionMode = SeedProjectionMode.Outbox,
            DefaultUserPassword = "LocalDevPassword!1"
        };

        var firstRun = await fixture.Orchestrator.RunAsync(options, "Development", dataset);
        Assert.True(firstRun.Executed);

        Assert.Equal(dataset.Users.Count, await fixture.IdentityDb.OutboxMessages.CountAsync());
        Assert.Equal(dataset.Customers.Count + dataset.Accounts.Count, await fixture.AccountDb.OutboxMessages.CountAsync());
        Assert.Equal(dataset.Cards.Count + dataset.CardXrefs.Count, await fixture.CardDb.OutboxMessages.CountAsync());
        // Historical transactions/payments must not emit balance-mutating outbox events
        Assert.Equal(0, await fixture.TransactionDb.OutboxMessages.CountAsync());
        Assert.Equal(0, await fixture.PaymentDb.OutboxMessages.CountAsync());
        // Historical facts are seeded directly in Reporting with deterministic card/customer linkage
        var facts = await fixture.ReportingDb.FactTransactions.AsNoTracking().ToListAsync();
        Assert.Equal(dataset.Transactions.Count + dataset.Payments.Count, facts.Count);
        Assert.All(facts, f => Assert.NotNull(f.CardNum));
        Assert.All(facts, f => Assert.NotNull(f.CustId));

        // Second run must not enqueue duplicate outbox messages for already-seeded records
        var secondRun = await fixture.Orchestrator.RunAsync(options, "Development", dataset);
        Assert.True(secondRun.Executed);
        Assert.Equal(dataset.Users.Count, await fixture.IdentityDb.OutboxMessages.CountAsync());
        Assert.Equal(dataset.Customers.Count + dataset.Accounts.Count, await fixture.AccountDb.OutboxMessages.CountAsync());
        Assert.Equal(dataset.Cards.Count + dataset.CardXrefs.Count, await fixture.CardDb.OutboxMessages.CountAsync());
        Assert.Equal(0, await fixture.TransactionDb.OutboxMessages.CountAsync());
        Assert.Equal(0, await fixture.PaymentDb.OutboxMessages.CountAsync());
    }

    [Fact]
    public async Task SeedData_SequenceSyncSql_AndSubsequentIdAllocationsDoNotCollide()
    {
        Assert.Contains("setval", SequenceSyncSql.CustomersSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GREATEST", SequenceSyncSql.CustomersSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("last_value", SequenceSyncSql.CustomersSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(AccountDbContext.CustomerIdSequenceName, SequenceSyncSql.CustomersSequence, StringComparison.Ordinal);

        Assert.Contains("setval", SequenceSyncSql.AccountsSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GREATEST", SequenceSyncSql.AccountsSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(AccountDbContext.AccountIdSequenceName, SequenceSyncSql.AccountsSequence, StringComparison.Ordinal);

        Assert.Contains("setval", SequenceSyncSql.TransactionsSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GREATEST", SequenceSyncSql.TransactionsSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(TransactionDbContext.TransactionIdSequenceName, SequenceSyncSql.TransactionsSequence, StringComparison.Ordinal);

        Assert.Contains("setval", SequenceSyncSql.PaymentsSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GREATEST", SequenceSyncSql.PaymentsSequence, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(PaymentDbContext.PaymentTranIdSequenceName, SequenceSyncSql.PaymentsSequence, StringComparison.Ordinal);

        using var fixture = new SeedTestFixture();
        var options = new SeedDataOptions
        {
            Enabled = true,
            ProjectionMode = SeedProjectionMode.Direct,
            DefaultUserPassword = "LocalDevPassword!1"
        };
        await fixture.Orchestrator.RunAsync(options, "Development");

        var nextCustId = await fixture.AccountDb.NextCustomerIdAsync();
        var nextAcctId = await fixture.AccountDb.NextAccountIdAsync();
        var nextTranId = await fixture.TransactionDb.NextTransactionIdAsync();
        var nextPaymentTranId = await fixture.PaymentDb.NextTransactionIdAsync();

        Assert.False(await fixture.AccountDb.Customers.AnyAsync(c => c.CustId == nextCustId));
        Assert.False(await fixture.AccountDb.Accounts.AnyAsync(a => a.AcctId == nextAcctId));
        Assert.False(await fixture.TransactionDb.Transactions.AnyAsync(t => t.TranId == nextTranId));
        Assert.False(await fixture.PaymentDb.Payments.AnyAsync(p => p.TranId == nextPaymentTranId));
    }

    [Fact]
    public void SeedData_EachServiceSeeder_AccessesOnlyOneOwningDbContext()
    {
        var seederTypes = typeof(IServiceSeeder).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface && typeof(IServiceSeeder).IsAssignableFrom(t))
            .ToList();

        Assert.Equal(6, seederTypes.Count);

        foreach (var type in seederTypes)
        {
            var dbContextParams = type.GetConstructors()
                .SelectMany(c => c.GetParameters())
                .Where(p => typeof(DbContext).IsAssignableFrom(p.ParameterType))
                .Select(p => p.ParameterType)
                .Distinct()
                .ToList();

            Assert.Single(dbContextParams);
        }
    }
}
