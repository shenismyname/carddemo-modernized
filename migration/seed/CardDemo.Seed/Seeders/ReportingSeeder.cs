using CardDemo.Reporting.Api.Consumers;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Seed.Seeders;

public sealed class ReportingSeeder(ReportingDbContext db) : IServiceSeeder
{
    public string ServiceName => "carddemo_reporting";

    public async Task<ServiceSeedResult> SeedAsync(
        SeedDataset dataset,
        SeedDataOptions options,
        CancellationToken cancellationToken = default)
    {
        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        if (options.ProjectionMode == SeedProjectionMode.Outbox)
        {
            return new ServiceSeedResult(
                ServiceName,
                new Dictionary<string, int>
                {
                    ["dim_user"] = await db.DimUsers.CountAsync(cancellationToken),
                    ["dim_customer"] = await db.DimCustomers.CountAsync(cancellationToken),
                    ["dim_account"] = await db.DimAccounts.CountAsync(cancellationToken),
                    ["dim_card"] = await db.DimCards.CountAsync(cancellationToken),
                    ["fact_transactions"] = await db.FactTransactions.CountAsync(cancellationToken)
                },
                new Dictionary<string, int>());
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        foreach (var evt in dataset.ToIdentityUserCreatedEvents())
        {
            var userId = evt.UserId.Trim().ToUpperInvariant();
            var exists = await db.DimUsers.AnyAsync(u => u.UserId == userId, cancellationToken);
            if (!exists)
            {
                db.DimUsers.Add(new DimUser
                {
                    UserId = userId,
                    FirstName = evt.FirstName.Trim(),
                    LastName = evt.LastName.Trim(),
                    UserType = char.ToUpperInvariant(evt.UserType),
                    IsDeleted = false,
                    UpdatedAt = evt.OccurredAt.ToUniversalTime()
                });
            }
        }

        foreach (var evt in dataset.ToCustomerUpsertedEvents())
        {
            var exists = await db.DimCustomers.AnyAsync(c => c.CustId == evt.CustId, cancellationToken);
            if (!exists)
            {
                db.DimCustomers.Add(new DimCustomer
                {
                    CustId = evt.CustId,
                    FirstName = evt.FirstName.Trim(),
                    MiddleName = evt.MiddleName?.Trim(),
                    LastName = evt.LastName.Trim(),
                    AddrLine1 = evt.AddrLine1?.Trim(),
                    AddrLine2 = evt.AddrLine2?.Trim(),
                    AddrLine3 = evt.AddrLine3?.Trim(),
                    StateCd = evt.StateCd?.Trim(),
                    CountryCd = evt.CountryCd?.Trim(),
                    Zip = evt.Zip?.Trim(),
                    SsnMasked = evt.SsnMasked?.Trim(),
                    FicoScore = evt.FicoScore,
                    UpdatedAt = evt.OccurredAt.ToUniversalTime()
                });
            }
        }

        foreach (var evt in dataset.ToAccountUpsertedEvents())
        {
            var exists = await db.DimAccounts.AnyAsync(a => a.AcctId == evt.AcctId, cancellationToken);
            if (!exists)
            {
                db.DimAccounts.Add(new DimAccount
                {
                    AcctId = evt.AcctId,
                    ActiveStatus = char.ToUpperInvariant(evt.Status),
                    CurrBal = evt.CurrBal,
                    CreditLimit = evt.CreditLimit,
                    GroupId = evt.GroupId?.Trim(),
                    UpdatedAt = evt.OccurredAt.ToUniversalTime()
                });
            }
        }

        var insertedCards = new HashSet<string>(StringComparer.Ordinal);
        foreach (var evt in dataset.ToCardUpsertedEvents())
        {
            var cardNum = evt.CardNum.Trim();
            var exists = await db.DimCards.AnyAsync(c => c.CardNum == cardNum, cancellationToken);
            if (!exists)
            {
                db.DimCards.Add(new DimCard
                {
                    CardNum = cardNum,
                    AcctId = evt.AcctId,
                    CustId = null,
                    EmbossedName = evt.EmbossedName.Trim(),
                    ExpirationDate = evt.ExpDate,
                    ActiveStatus = char.ToUpperInvariant(evt.Status),
                    UpdatedAt = evt.OccurredAt.ToUniversalTime()
                });
                insertedCards.Add(cardNum);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var evt in dataset.ToCardXrefUpsertedEvents())
        {
            var cardNum = evt.CardNum.Trim();
            var existing = await db.DimCards.FirstOrDefaultAsync(c => c.CardNum == cardNum, cancellationToken);
            if (existing is null)
            {
                db.DimCards.Add(new DimCard
                {
                    CardNum = cardNum,
                    AcctId = evt.AcctId,
                    CustId = evt.CustId,
                    UpdatedAt = evt.OccurredAt.ToUniversalTime()
                });
            }
            else if (insertedCards.Contains(cardNum) || existing.CustId is null)
            {
                existing.AcctId = evt.AcctId;
                existing.CustId = evt.CustId;
                existing.UpdatedAt = evt.OccurredAt.ToUniversalTime();
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var allDimCards = await db.DimCards.AsNoTracking()
            .OrderBy(c => c.CardNum)
            .ToListAsync(cancellationToken);
        var cardCustMap = allDimCards.ToDictionary(c => c.CardNum, c => c.CustId, StringComparer.Ordinal);

        foreach (var evt in dataset.ToTransactionPostedEvents())
        {
            var tranId = evt.TranId.Trim();
            var cardNum = evt.CardNum.Trim();
            var typeCd = evt.TypeCd.Trim();
            cardCustMap.TryGetValue(cardNum, out var custId);

            var exists = await db.FactTransactions.AnyAsync(f => f.TranId == tranId, cancellationToken);
            if (!exists)
            {
                db.FactTransactions.Add(new FactTransaction
                {
                    TranId = tranId,
                    TypeCd = typeCd,
                    CatCd = evt.CatCd,
                    Amt = evt.Amt,
                    CardNum = cardNum,
                    AcctId = evt.AcctId,
                    CustId = custId,
                    MerchantId = evt.MerchantId,
                    MerchantName = evt.MerchantName?.Trim(),
                    MerchantCity = evt.MerchantCity?.Trim(),
                    MerchantZip = evt.MerchantZip?.Trim(),
                    OrigTs = evt.OrigTs.ToUniversalTime(),
                    EventSource = "transaction.posted"
                });
            }
        }

        var acctPrimaryCardMap = allDimCards
            .GroupBy(c => c.AcctId)
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var evt in dataset.ToPaymentBillPaidEvents())
        {
            var tranId = evt.TranId.Trim();
            acctPrimaryCardMap.TryGetValue(evt.AcctId, out var primaryCard);

            var exists = await db.FactTransactions.AnyAsync(f => f.TranId == tranId, cancellationToken);
            if (!exists)
            {
                db.FactTransactions.Add(new FactTransaction
                {
                    TranId = tranId,
                    TypeCd = PaymentBillPaidConsumer.PaymentTypeCode,
                    CatCd = PaymentBillPaidConsumer.ElectronicPaymentCategoryCode,
                    Amt = evt.Amount,
                    CardNum = primaryCard?.CardNum,
                    AcctId = evt.AcctId,
                    CustId = primaryCard?.CustId,
                    MerchantName = PaymentBillPaidConsumer.DefaultPaymentMerchantName,
                    OrigTs = evt.PaidTs.ToUniversalTime(),
                    EventSource = "payment.billpaid"
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var actual = new Dictionary<string, int>
        {
            ["dim_user"] = await db.DimUsers.CountAsync(cancellationToken),
            ["dim_customer"] = await db.DimCustomers.CountAsync(cancellationToken),
            ["dim_account"] = await db.DimAccounts.CountAsync(cancellationToken),
            ["dim_card"] = await db.DimCards.CountAsync(cancellationToken),
            ["fact_transactions"] = await db.FactTransactions.CountAsync(cancellationToken)
        };

        var expected = new Dictionary<string, int>
        {
            ["dim_user"] = dataset.Users.Count,
            ["dim_customer"] = dataset.Customers.Count,
            ["dim_account"] = dataset.Accounts.Count,
            ["dim_card"] = dataset.Cards.Count,
            ["fact_transactions"] = dataset.Transactions.Count + dataset.Payments.Count
        };

        return new ServiceSeedResult(ServiceName, actual, expected);
    }
}
