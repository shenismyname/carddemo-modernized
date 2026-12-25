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
            var existing = await db.Customers.FirstOrDefaultAsync(c => c.CustId == src.CustId, cancellationToken);
            if (existing is null)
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
            else
            {
                existing.FirstName = src.FirstName;
                existing.MiddleName = src.MiddleName;
                existing.LastName = src.LastName;
                existing.AddrLine1 = src.AddrLine1;
                existing.AddrLine2 = src.AddrLine2;
                existing.AddrLine3 = src.AddrLine3;
                existing.StateCd = src.StateCd;
                existing.CountryCd = src.CountryCd;
                existing.Zip = src.Zip;
                existing.Phone1 = src.Phone1;
                existing.Phone2 = src.Phone2;
                existing.Ssn = src.Ssn;
                existing.GovtId = src.GovtId;
                existing.Dob = src.Dob;
                existing.EftAccountId = src.EftAccountId;
                existing.PriCardHolderInd = src.PriCardHolderInd;
                existing.FicoScore = src.FicoScore;
            }
        }

        foreach (var src in dataset.Accounts)
        {
            var existing = await db.Accounts.FirstOrDefaultAsync(a => a.AcctId == src.AcctId, cancellationToken);
            if (existing is null)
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
            else
            {
                existing.ActiveStatus = src.ActiveStatus;
                existing.CurrBal = src.CurrBal;
                existing.CreditLimit = src.CreditLimit;
                existing.CashCreditLimit = src.CashCreditLimit;
                existing.OpenDate = src.OpenDate;
                existing.ExpirationDate = src.ExpirationDate;
                existing.ReissueDate = src.ReissueDate;
                existing.CurrCycCredit = src.CurrCycCredit;
                existing.CurrCycDebit = src.CurrCycDebit;
                existing.AddrZip = src.AddrZip;
                existing.GroupId = src.GroupId;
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
