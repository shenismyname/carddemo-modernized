using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.Account.Api.Entities;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Seed.Seeders;

public sealed class AccountSeeder(AccountDbContext db) : IServiceSeeder
{
    public string ServiceName => "carddemo_account";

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

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        foreach (var src in dataset.Customers)
        {
            var exists = await db.Customers.AnyAsync(c => c.CustId == src.CustId, cancellationToken);
            if (!exists)
            {
                db.Customers.Add(new Customer
                {
                    CustId = src.CustId,
                    FirstName = src.FirstName,
                    MiddleName = src.MiddleName,
                    LastName = src.LastName,
                    AddrLine1 = src.AddrLine1,
                    AddrLine2 = src.AddrLine2,
                    AddrLine3 = src.AddrLine3,
                    StateCd = src.StateCd,
                    CountryCd = src.CountryCd,
                    Zip = src.Zip,
                    Phone1 = src.Phone1,
                    Phone2 = src.Phone2,
                    Ssn = src.Ssn,
                    GovtId = src.GovtId,
                    Dob = src.Dob,
                    EftAccountId = src.EftAccountId,
                    PriCardHolderInd = src.PriCardHolderInd,
                    FicoScore = src.FicoScore
                });

                if (options.ProjectionMode == SeedProjectionMode.Outbox)
                {
                    db.EnqueueOutbox(new AccountCustomerUpserted(
                        src.CustId,
                        src.FirstName,
                        src.MiddleName,
                        src.LastName,
                        src.AddrLine1,
                        src.AddrLine2,
                        src.AddrLine3,
                        src.StateCd,
                        src.CountryCd,
                        src.Zip,
                        SsnMasker.Mask(src.Ssn),
                        src.FicoScore)
                    {
                        OccurredAt = dataset.SeedTimestamp
                    });
                }
            }
        }

        foreach (var src in dataset.Accounts)
        {
            var exists = await db.Accounts.AnyAsync(a => a.AcctId == src.AcctId, cancellationToken);
            if (!exists)
            {
                db.Accounts.Add(new Account.Api.Entities.Account
                {
                    AcctId = src.AcctId,
                    ActiveStatus = src.ActiveStatus,
                    CurrBal = src.CurrBal,
                    CreditLimit = src.CreditLimit,
                    CashCreditLimit = src.CashCreditLimit,
                    OpenDate = src.OpenDate,
                    ExpirationDate = src.ExpirationDate,
                    ReissueDate = src.ReissueDate,
                    CurrCycCredit = src.CurrCycCredit,
                    CurrCycDebit = src.CurrCycDebit,
                    AddrZip = src.AddrZip,
                    GroupId = src.GroupId
                });

                if (options.ProjectionMode == SeedProjectionMode.Outbox)
                {
                    db.EnqueueOutbox(new AccountUpserted(
                        src.AcctId,
                        src.ActiveStatus,
                        src.CurrBal,
                        src.CreditLimit,
                        src.GroupId)
                    {
                        OccurredAt = dataset.SeedTimestamp
                    });
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        if (db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlRawAsync(SequenceSyncSql.CustomersSequence, cancellationToken);
            await db.Database.ExecuteSqlRawAsync(SequenceSyncSql.AccountsSequence, cancellationToken);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var customerCount = await db.Customers.CountAsync(cancellationToken);
        var accountCount = await db.Accounts.CountAsync(cancellationToken);

        return new ServiceSeedResult(
            ServiceName,
            new Dictionary<string, int>
            {
                ["customers"] = customerCount,
                ["accounts"] = accountCount
            },
            new Dictionary<string, int>
            {
                ["customers"] = dataset.Customers.Count,
                ["accounts"] = dataset.Accounts.Count
            });
    }
}
