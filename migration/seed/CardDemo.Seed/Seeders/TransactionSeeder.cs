using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Seed.Seeders;

public sealed class TransactionSeeder(TransactionDbContext db) : IServiceSeeder
{
    public string ServiceName => "carddemo_transaction";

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

        foreach (var src in dataset.TranTypes)
        {
            var existing = await db.TranTypes.FirstOrDefaultAsync(t => t.TypeCd == src.TypeCd, cancellationToken);
            if (existing is null)
            {
                db.TranTypes.Add(new TranType
                {
                    TypeCd = src.TypeCd,
                    Description = src.Description
                });
            }
            else
            {
                existing.Description = src.Description;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var src in dataset.TranCategories)
        {
            var existing = await db.TranCategories.FirstOrDefaultAsync(
                c => c.TypeCd == src.TypeCd && c.CatCd == src.CatCd,
                cancellationToken);
            if (existing is null)
            {
                db.TranCategories.Add(new TranCategory
                {
                    TypeCd = src.TypeCd,
                    CatCd = src.CatCd,
                    Description = src.Description
                });
            }
            else
            {
                existing.Description = src.Description;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var src in dataset.DisclosureGroups)
        {
            var existing = await db.DisclosureGroups.FirstOrDefaultAsync(
                d => d.AcctGroupId == src.AcctGroupId &&
                     d.TranTypeCd == src.TranTypeCd &&
                     d.TranCatCd == src.TranCatCd,
                cancellationToken);
            if (existing is null)
            {
                db.DisclosureGroups.Add(new DisclosureGroup
                {
                    AcctGroupId = src.AcctGroupId,
                    TranTypeCd = src.TranTypeCd,
                    TranCatCd = src.TranCatCd,
                    InterestRate = src.InterestRate
                });
            }
            else
            {
                existing.InterestRate = src.InterestRate;
            }
        }

        var cardAcctMap = dataset.CardXrefs.ToDictionary(x => x.CardNum, x => x.AcctId, StringComparer.Ordinal);

        foreach (var src in dataset.Transactions)
        {
            var existing = await db.Transactions.FirstOrDefaultAsync(t => t.TranId == src.TranId, cancellationToken);
            if (existing is null)
            {
                db.Transactions.Add(new Transaction.Api.Entities.Transaction
                {
                    TranId = src.TranId,
                    TypeCd = src.TypeCd,
                    CatCd = src.CatCd,
                    Source = src.Source,
                    Description = src.Description,
                    Amt = src.Amt,
                    MerchantId = src.MerchantId,
                    MerchantName = src.MerchantName,
                    MerchantCity = src.MerchantCity,
                    MerchantZip = src.MerchantZip,
                    CardNum = src.CardNum,
                    OrigTs = src.OrigTs,
                    ProcTs = src.ProcTs
                });

                if (options.ProjectionMode == SeedProjectionMode.Outbox)
                {
                    db.EnqueueOutbox(new TransactionPosted(
                        src.TranId,
                        src.TypeCd,
                        src.CatCd,
                        src.Amt,
                        src.CardNum,
                        cardAcctMap[src.CardNum],
                        src.MerchantId,
                        src.MerchantName,
                        src.MerchantCity,
                        src.MerchantZip,
                        src.OrigTs)
                    {
                        OccurredAt = dataset.SeedTimestamp
                    });
                }
            }
            else
            {
                existing.TypeCd = src.TypeCd;
                existing.CatCd = src.CatCd;
                existing.Source = src.Source;
                existing.Description = src.Description;
                existing.Amt = src.Amt;
                existing.MerchantId = src.MerchantId;
                existing.MerchantName = src.MerchantName;
                existing.MerchantCity = src.MerchantCity;
                existing.MerchantZip = src.MerchantZip;
                existing.CardNum = src.CardNum;
                existing.OrigTs = src.OrigTs;
                existing.ProcTs = src.ProcTs;
            }
        }

        foreach (var src in dataset.TranCatBalances)
        {
            var existing = await db.TranCatBalances.FirstOrDefaultAsync(
                b => b.AcctId == src.AcctId && b.TypeCd == src.TypeCd && b.CatCd == src.CatCd,
                cancellationToken);
            if (existing is null)
            {
                db.TranCatBalances.Add(new TranCatBal
                {
                    AcctId = src.AcctId,
                    TypeCd = src.TypeCd,
                    CatCd = src.CatCd,
                    Balance = src.Balance
                });
            }
            else
            {
                existing.Balance = src.Balance;
            }
        }

        if (options.ProjectionMode == SeedProjectionMode.Direct)
        {
            foreach (var evt in dataset.ToCardUpsertedEvents())
            {
                var cardNum = evt.CardNum.Trim();
                var existing = await db.CardProjections.FirstOrDefaultAsync(c => c.CardNum == cardNum, cancellationToken);
                if (existing is null)
                {
                    db.CardProjections.Add(CardProjection.FromEvent(evt));
                }
                else
                {
                    existing.Apply(evt);
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            foreach (var evt in dataset.ToCardXrefUpsertedEvents())
            {
                var cardNum = evt.CardNum.Trim();
                var existing = await db.CardProjections.FirstOrDefaultAsync(c => c.CardNum == cardNum, cancellationToken);
                if (existing is null)
                {
                    db.CardProjections.Add(CardProjection.FromEvent(evt));
                }
                else
                {
                    existing.Apply(evt);
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        if (db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlRawAsync(SequenceSyncSql.TransactionsSequence, cancellationToken);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var actual = new Dictionary<string, int>
        {
            ["tran_types"] = await db.TranTypes.CountAsync(cancellationToken),
            ["tran_categories"] = await db.TranCategories.CountAsync(cancellationToken),
            ["disclosure_groups"] = await db.DisclosureGroups.CountAsync(cancellationToken),
            ["transactions"] = await db.Transactions.CountAsync(cancellationToken),
            ["tran_cat_bal"] = await db.TranCatBalances.CountAsync(cancellationToken),
            ["card_projection"] = await db.CardProjections.CountAsync(cancellationToken)
        };

        var expected = new Dictionary<string, int>
        {
            ["tran_types"] = dataset.TranTypes.Count,
            ["tran_categories"] = dataset.TranCategories.Count,
            ["disclosure_groups"] = dataset.DisclosureGroups.Count,
            ["transactions"] = dataset.Transactions.Count,
            ["tran_cat_bal"] = dataset.TranCatBalances.Count
        };
        if (options.ProjectionMode == SeedProjectionMode.Direct)
        {
            expected["card_projection"] = dataset.CardXrefs.Count;
        }

        return new ServiceSeedResult(ServiceName, actual, expected);
    }
}
