using CardDemo.Account.Api.Dtos;
using CardDemo.Account.Api.Entities;
using CardDemo.Card.Api.Entities;
using CardDemo.Contracts.Events;
using CardDemo.Identity.Api.Entities;
using CardDemo.Payment.Api.Entities;
using CardDemo.Transaction.Api.Entities;

namespace CardDemo.Seed;

public sealed record SeedUserSpec(string UserId, string FirstName, string LastName, char UserType);

public sealed record SeedDataset(
    DateTimeOffset SeedTimestamp,
    IReadOnlyList<SeedUserSpec> Users,
    IReadOnlyList<Customer> Customers,
    IReadOnlyList<Account.Api.Entities.Account> Accounts,
    IReadOnlyList<Card.Api.Entities.Card> Cards,
    IReadOnlyList<CardXref> CardXrefs,
    IReadOnlyList<TranType> TranTypes,
    IReadOnlyList<TranCategory> TranCategories,
    IReadOnlyList<DisclosureGroup> DisclosureGroups,
    IReadOnlyList<Transaction.Api.Entities.Transaction> Transactions,
    IReadOnlyList<TranCatBal> TranCatBalances,
    IReadOnlyList<Payment.Api.Entities.Payment> Payments)
{
    public static readonly DateTimeOffset DefaultTimestamp =
        new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    public static SeedDataset CreateDefault()
    {
        var ts = DefaultTimestamp;

        var users = new SeedUserSpec[]
        {
            new("ADMIN001", "System", "Admin", 'A'),
            new("ADMIN002", "Maya", "Lin", 'A'),
            new("USER0001", "Alex", "Rivera", 'U'),
            new("USER0002", "Jordan", "Patel", 'U')
        };

        var customers = new Customer[]
        {
            new()
            {
                CustId = 100000001,
                FirstName = "Alice",
                MiddleName = "M",
                LastName = "Morgan",
                AddrLine1 = "120 Broadway",
                AddrLine2 = "Suite 400",
                AddrLine3 = "New York",
                StateCd = "NY",
                CountryCd = "USA",
                Zip = "10271",
                Phone1 = "(212)555-0101",
                Phone2 = "(212)555-0199",
                Ssn = "111223333",
                GovtId = "NY-849201",
                Dob = new DateOnly(1985, 4, 14),
                EftAccountId = "EFT0000001",
                PriCardHolderInd = 'Y',
                FicoScore = 780
            },
            new()
            {
                CustId = 100000002,
                FirstName = "Robert",
                MiddleName = "J",
                LastName = "Chen",
                AddrLine1 = "450 Market St",
                AddrLine2 = "Floor 8",
                AddrLine3 = "San Francisco",
                StateCd = "CA",
                CountryCd = "USA",
                Zip = "94105",
                Phone1 = "(415)555-0142",
                Phone2 = null,
                Ssn = "222334444",
                GovtId = "CA-553910",
                Dob = new DateOnly(1979, 9, 22),
                EftAccountId = "EFT0000002",
                PriCardHolderInd = 'Y',
                FicoScore = 725
            },
            new()
            {
                CustId = 100000003,
                FirstName = "Priya",
                MiddleName = "K",
                LastName = "Nair",
                AddrLine1 = "700 Congress Ave",
                AddrLine2 = null,
                AddrLine3 = "Austin",
                StateCd = "TX",
                CountryCd = "USA",
                Zip = "78701",
                Phone1 = "(512)555-0177",
                Phone2 = "(512)555-0188",
                Ssn = "333445555",
                GovtId = "TX-209481",
                Dob = new DateOnly(1992, 1, 30),
                EftAccountId = "EFT0000003",
                PriCardHolderInd = 'Y',
                FicoScore = 650
            },
            new()
            {
                CustId = 100000004,
                FirstName = "David",
                MiddleName = "L",
                LastName = "Brooks",
                AddrLine1 = "233 S Wacker Dr",
                AddrLine2 = "Unit 18B",
                AddrLine3 = "Chicago",
                StateCd = "IL",
                CountryCd = "USA",
                Zip = "60606",
                Phone1 = "(312)555-0123",
                Phone2 = null,
                Ssn = "444556666",
                GovtId = "IL-774120",
                Dob = new DateOnly(1974, 11, 5),
                EftAccountId = "EFT0000004",
                PriCardHolderInd = 'Y',
                FicoScore = 805
            }
        };

        var accounts = new Account.Api.Entities.Account[]
        {
            new()
            {
                AcctId = 10000000001,
                ActiveStatus = 'Y',
                CurrBal = 1425.50m,
                CreditLimit = 10000.00m,
                CashCreditLimit = 2500.00m,
                OpenDate = new DateOnly(2020, 3, 1),
                ExpirationDate = new DateOnly(2028, 3, 31),
                ReissueDate = new DateOnly(2024, 3, 1),
                CurrCycCredit = 285.00m,
                CurrCycDebit = 1710.50m,
                AddrZip = "10271",
                GroupId = "A000000001"
            },
            new()
            {
                AcctId = 10000000002,
                ActiveStatus = 'Y',
                CurrBal = -125.00m,
                CreditLimit = 7500.00m,
                CashCreditLimit = 1500.00m,
                OpenDate = new DateOnly(2021, 6, 15),
                ExpirationDate = new DateOnly(2029, 6, 30),
                ReissueDate = new DateOnly(2025, 6, 15),
                CurrCycCredit = 500.00m,
                CurrCycDebit = 375.00m,
                AddrZip = "94105",
                GroupId = "A000000002"
            },
            new()
            {
                AcctId = 10000000003,
                ActiveStatus = 'Y',
                CurrBal = 3850.75m,
                CreditLimit = 5000.00m,
                CashCreditLimit = 1000.00m,
                OpenDate = new DateOnly(2022, 9, 10),
                ExpirationDate = new DateOnly(2027, 9, 30),
                ReissueDate = null,
                CurrCycCredit = 40.00m,
                CurrCycDebit = 892.90m,
                AddrZip = "78701",
                GroupId = "DEFAULT"
            },
            new()
            {
                AcctId = 10000000004,
                ActiveStatus = 'N',
                CurrBal = 0.00m,
                CreditLimit = 15000.00m,
                CashCreditLimit = 3000.00m,
                OpenDate = new DateOnly(2019, 1, 20),
                ExpirationDate = new DateOnly(2026, 1, 31),
                ReissueDate = null,
                CurrCycCredit = 0.00m,
                CurrCycDebit = 0.00m,
                AddrZip = "60606",
                GroupId = "A000000001"
            }
        };

        var cards = new Card.Api.Entities.Card[]
        {
            new()
            {
                CardNum = "4000123400000001",
                AcctId = 10000000001,
                CvvCd = 101,
                EmbossedName = "ALICE M MORGAN",
                ExpirationDate = new DateOnly(2028, 3, 31),
                ActiveStatus = 'Y'
            },
            new()
            {
                CardNum = "4000123400000002",
                AcctId = 10000000001,
                CvvCd = 202,
                EmbossedName = "ALICE MORGAN TRAVEL",
                ExpirationDate = new DateOnly(2028, 3, 31),
                ActiveStatus = 'Y'
            },
            new()
            {
                CardNum = "4000123400000003",
                AcctId = 10000000002,
                CvvCd = 303,
                EmbossedName = "ROBERT J CHEN",
                ExpirationDate = new DateOnly(2029, 6, 30),
                ActiveStatus = 'Y'
            },
            new()
            {
                CardNum = "4000123400000004",
                AcctId = 10000000003,
                CvvCd = 404,
                EmbossedName = "PRIYA K NAIR",
                ExpirationDate = new DateOnly(2027, 9, 30),
                ActiveStatus = 'Y'
            },
            new()
            {
                CardNum = "4000123400000005",
                AcctId = 10000000004,
                CvvCd = 505,
                EmbossedName = "DAVID L BROOKS",
                ExpirationDate = new DateOnly(2026, 1, 31),
                ActiveStatus = 'N'
            }
        };

        var cardXrefs = new CardXref[]
        {
            new() { CardNum = "4000123400000001", CustId = 100000001, AcctId = 10000000001 },
            new() { CardNum = "4000123400000002", CustId = 100000001, AcctId = 10000000001 },
            new() { CardNum = "4000123400000003", CustId = 100000002, AcctId = 10000000002 },
            new() { CardNum = "4000123400000004", CustId = 100000003, AcctId = 10000000003 },
            new() { CardNum = "4000123400000005", CustId = 100000004, AcctId = 10000000004 }
        };

        var tranTypes = new TranType[]
        {
            new() { TypeCd = "01", Description = "Purchase" },
            new() { TypeCd = "02", Description = "Payment" },
            new() { TypeCd = "03", Description = "Credit" },
            new() { TypeCd = "04", Description = "Authorization" },
            new() { TypeCd = "05", Description = "Refund" },
            new() { TypeCd = "06", Description = "Reversal" },
            new() { TypeCd = "07", Description = "Adjustment" }
        };

        var tranCategories = new TranCategory[]
        {
            new() { TypeCd = "01", CatCd = 1, Description = "Regular Sales Draft" },
            new() { TypeCd = "01", CatCd = 2, Description = "Regular Cash Advance" },
            new() { TypeCd = "01", CatCd = 3, Description = "Convenience Check Debit" },
            new() { TypeCd = "01", CatCd = 4, Description = "ATM Cash Advance" },
            new() { TypeCd = "01", CatCd = 5, Description = "Interest Amount" },
            new() { TypeCd = "02", CatCd = 1, Description = "Cash payment" },
            new() { TypeCd = "02", CatCd = 2, Description = "Electronic payment" },
            new() { TypeCd = "02", CatCd = 3, Description = "Check payment" },
            new() { TypeCd = "03", CatCd = 1, Description = "Credit to Account" },
            new() { TypeCd = "03", CatCd = 2, Description = "Credit to Purchase balance" },
            new() { TypeCd = "03", CatCd = 3, Description = "Credit to Cash balance" },
            new() { TypeCd = "04", CatCd = 1, Description = "Zero dollar authorization" },
            new() { TypeCd = "04", CatCd = 2, Description = "Online purchase authorization" },
            new() { TypeCd = "04", CatCd = 3, Description = "Travel booking authorization" },
            new() { TypeCd = "05", CatCd = 1, Description = "Refund credit" },
            new() { TypeCd = "06", CatCd = 1, Description = "Fraud reversal" },
            new() { TypeCd = "06", CatCd = 2, Description = "Non-fraud reversal" },
            new() { TypeCd = "07", CatCd = 1, Description = "Sales draft credit adjustment" }
        };

        var disclosureGroups = new DisclosureGroup[]
        {
            new() { AcctGroupId = "A000000001", TranTypeCd = "01", TranCatCd = 1, InterestRate = 14.99m },
            new() { AcctGroupId = "A000000001", TranTypeCd = "01", TranCatCd = 2, InterestRate = 22.99m },
            new() { AcctGroupId = "A000000001", TranTypeCd = "01", TranCatCd = 4, InterestRate = 24.99m },
            new() { AcctGroupId = "A000000001", TranTypeCd = "02", TranCatCd = 2, InterestRate = 0.00m },
            new() { AcctGroupId = "A000000002", TranTypeCd = "01", TranCatCd = 1, InterestRate = 18.99m },
            new() { AcctGroupId = "A000000002", TranTypeCd = "01", TranCatCd = 2, InterestRate = 24.99m },
            new() { AcctGroupId = "A000000002", TranTypeCd = "01", TranCatCd = 4, InterestRate = 26.99m },
            new() { AcctGroupId = "A000000002", TranTypeCd = "02", TranCatCd = 2, InterestRate = 0.00m },
            new() { AcctGroupId = "DEFAULT", TranTypeCd = "01", TranCatCd = 1, InterestRate = 19.99m },
            new() { AcctGroupId = "DEFAULT", TranTypeCd = "01", TranCatCd = 2, InterestRate = 26.99m },
            new() { AcctGroupId = "DEFAULT", TranTypeCd = "01", TranCatCd = 4, InterestRate = 28.99m },
            new() { AcctGroupId = "DEFAULT", TranTypeCd = "02", TranCatCd = 2, InterestRate = 0.00m }
        };

        var transactions = new Transaction.Api.Entities.Transaction[]
        {
            new()
            {
                TranId = "0000000000000001",
                TypeCd = "01",
                CatCd = 1,
                Source = "POS",
                Description = "Grocery purchase - Whole Foods",
                Amt = 245.50m,
                MerchantId = 500000001,
                MerchantName = "WHOLE FOODS MARKET",
                MerchantCity = "New York",
                MerchantZip = "10271",
                CardNum = "4000123400000001",
                OrigTs = ts.AddDays(-20),
                ProcTs = ts.AddDays(-20).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000002",
                TypeCd = "01",
                CatCd = 1,
                Source = "ONLINE",
                Description = "Airline ticket booking",
                Amt = 1180.00m,
                MerchantId = 500000002,
                MerchantName = "DELTA AIR LINES",
                MerchantCity = "Atlanta",
                MerchantZip = "30320",
                CardNum = "4000123400000002",
                OrigTs = ts.AddDays(-18),
                ProcTs = ts.AddDays(-18).AddHours(2)
            },
            new()
            {
                TranId = "0000000000000003",
                TypeCd = "01",
                CatCd = 2,
                Source = "ATM",
                Description = "Branch cash advance",
                Amt = 200.00m,
                MerchantId = 500000003,
                MerchantName = "METRO BANK BRANCH",
                MerchantCity = "New York",
                MerchantZip = "10005",
                CardNum = "4000123400000001",
                OrigTs = ts.AddDays(-15),
                ProcTs = ts.AddDays(-15).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000004",
                TypeCd = "05",
                CatCd = 1,
                Source = "ONLINE",
                Description = "Merchandise return refund",
                Amt = -85.00m,
                MerchantId = 500000001,
                MerchantName = "WHOLE FOODS MARKET",
                MerchantCity = "New York",
                MerchantZip = "10271",
                CardNum = "4000123400000001",
                OrigTs = ts.AddDays(-12),
                ProcTs = ts.AddDays(-12).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000005",
                TypeCd = "03",
                CatCd = 2,
                Source = "ONLINE",
                Description = "Statement credit promotion",
                Amt = -200.00m,
                MerchantId = 500000004,
                MerchantName = "CARDDEMO REWARDS",
                MerchantCity = "New York",
                MerchantZip = "10271",
                CardNum = "4000123400000002",
                OrigTs = ts.AddDays(-10),
                ProcTs = ts.AddDays(-10).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000006",
                TypeCd = "01",
                CatCd = 1,
                Source = "POS",
                Description = "Electronics purchase",
                Amt = 375.00m,
                MerchantId = 500000005,
                MerchantName = "BAY AREA ELECTRONICS",
                MerchantCity = "San Francisco",
                MerchantZip = "94105",
                CardNum = "4000123400000003",
                OrigTs = ts.AddDays(-14),
                ProcTs = ts.AddDays(-14).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000007",
                TypeCd = "01",
                CatCd = 1,
                Source = "POS",
                Description = "Home improvement supplies",
                Amt = 520.25m,
                MerchantId = 500000006,
                MerchantName = "AUSTIN HARDWARE CO",
                MerchantCity = "Austin",
                MerchantZip = "78701",
                CardNum = "4000123400000004",
                OrigTs = ts.AddDays(-11),
                ProcTs = ts.AddDays(-11).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000008",
                TypeCd = "01",
                CatCd = 1,
                Source = "ONLINE",
                Description = "Cloud hosting subscription",
                Amt = 330.50m,
                MerchantId = 500000007,
                MerchantName = "LONE STAR CLOUD",
                MerchantCity = "Austin",
                MerchantZip = "78701",
                CardNum = "4000123400000004",
                OrigTs = ts.AddDays(-8),
                ProcTs = ts.AddDays(-8).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000009",
                TypeCd = "01",
                CatCd = 5,
                Source = "BATCH",
                Description = "Monthly finance charge",
                Amt = 42.15m,
                MerchantId = null,
                MerchantName = "CARDDEMO INTEREST",
                MerchantCity = "Austin",
                MerchantZip = "78701",
                CardNum = "4000123400000004",
                OrigTs = ts.AddDays(-5),
                ProcTs = ts.AddDays(-5).AddHours(1)
            },
            new()
            {
                TranId = "0000000000000010",
                TypeCd = "07",
                CatCd = 1,
                Source = "ONLINE",
                Description = "Billing dispute credit adjustment",
                Amt = -40.00m,
                MerchantId = 500000006,
                MerchantName = "AUSTIN HARDWARE CO",
                MerchantCity = "Austin",
                MerchantZip = "78701",
                CardNum = "4000123400000004",
                OrigTs = ts.AddDays(-3),
                ProcTs = ts.AddDays(-3).AddHours(1)
            }
        };

        var tranCatBalances = new TranCatBal[]
        {
            new() { AcctId = 10000000001, TypeCd = "01", CatCd = 1, Balance = 1425.50m },
            new() { AcctId = 10000000001, TypeCd = "01", CatCd = 2, Balance = 200.00m },
            new() { AcctId = 10000000001, TypeCd = "05", CatCd = 1, Balance = -85.00m },
            new() { AcctId = 10000000002, TypeCd = "01", CatCd = 1, Balance = 375.00m },
            new() { AcctId = 10000000002, TypeCd = "02", CatCd = 2, Balance = -500.00m },
            new() { AcctId = 10000000003, TypeCd = "01", CatCd = 1, Balance = 3808.60m },
            new() { AcctId = 10000000003, TypeCd = "01", CatCd = 5, Balance = 42.15m }
        };

        var payments = new Payment.Api.Entities.Payment[]
        {
            new()
            {
                PaymentId = Guid.Parse("11111111-1111-4111-8111-111111111101"),
                AcctId = 10000000001,
                Amount = 200.00m,
                TranId = "PAY0000000000001",
                Status = PaymentStatus.Confirmed,
                PaidTs = ts.AddDays(-7)
            },
            new()
            {
                PaymentId = Guid.Parse("11111111-1111-4111-8111-111111111102"),
                AcctId = 10000000002,
                Amount = 500.00m,
                TranId = "PAY0000000000002",
                Status = PaymentStatus.Confirmed,
                PaidTs = ts.AddDays(-6)
            }
        };

        return new SeedDataset(
            ts,
            users,
            customers,
            accounts,
            cards,
            cardXrefs,
            tranTypes,
            tranCategories,
            disclosureGroups,
            transactions,
            tranCatBalances,
            payments);
    }

    public IEnumerable<IdentityUserCreated> ToIdentityUserCreatedEvents() =>
        Users.Select(u => new IdentityUserCreated(u.UserId, u.FirstName, u.LastName, u.UserType)
        {
            OccurredAt = SeedTimestamp
        });

    public IEnumerable<AccountCustomerUpserted> ToCustomerUpsertedEvents() =>
        Customers.Select(c => new AccountCustomerUpserted(
            c.CustId,
            c.FirstName,
            c.MiddleName,
            c.LastName,
            c.AddrLine1,
            c.AddrLine2,
            c.AddrLine3,
            c.StateCd,
            c.CountryCd,
            c.Zip,
            SsnMasker.Mask(c.Ssn),
            c.FicoScore)
        {
            OccurredAt = SeedTimestamp
        });

    public IEnumerable<AccountUpserted> ToAccountUpsertedEvents() =>
        Accounts.Select(a => new AccountUpserted(
            a.AcctId,
            a.ActiveStatus,
            a.CurrBal,
            a.CreditLimit,
            a.GroupId)
        {
            OccurredAt = SeedTimestamp
        });

    public IEnumerable<CardUpserted> ToCardUpsertedEvents() =>
        Cards.Select(c => new CardUpserted(
            c.CardNum,
            c.AcctId,
            c.EmbossedName,
            c.ExpirationDate,
            c.ActiveStatus)
        {
            OccurredAt = SeedTimestamp
        });

    public IEnumerable<CardXrefUpserted> ToCardXrefUpsertedEvents() =>
        CardXrefs.Select(x => new CardXrefUpserted(x.CardNum, x.CustId, x.AcctId)
        {
            OccurredAt = SeedTimestamp
        });

    public IEnumerable<TransactionPosted> ToTransactionPostedEvents()
    {
        var cardAcctMap = CardXrefs.ToDictionary(x => x.CardNum, x => x.AcctId, StringComparer.Ordinal);
        return Transactions.Select(t => new TransactionPosted(
            t.TranId,
            t.TypeCd,
            t.CatCd,
            t.Amt,
            t.CardNum,
            cardAcctMap[t.CardNum],
            t.MerchantId,
            t.MerchantName,
            t.MerchantCity,
            t.MerchantZip,
            t.OrigTs)
        {
            OccurredAt = SeedTimestamp
        });
    }

    public IEnumerable<PaymentBillPaid> ToPaymentBillPaidEvents() =>
        Payments.Select(p => new PaymentBillPaid(p.AcctId, p.Amount, p.TranId, p.PaidTs)
        {
            OccurredAt = SeedTimestamp
        });
}
