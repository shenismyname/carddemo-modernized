using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Card.Api.Data;
using CardDemo.Card.Api.Entities;
using CardDemo.Contracts.Events;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Seed.Seeders;

public sealed class CardSeeder(CardDbContext db) : IServiceSeeder
{
    public string ServiceName => "carddemo_card";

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

        var cardAcctByNum = new Dictionary<string, long>(StringComparer.Ordinal);

        foreach (var src in dataset.Cards)
        {
            var existingCard = await db.Cards.AsNoTracking()
                .FirstOrDefaultAsync(c => c.CardNum == src.CardNum, cancellationToken);
            if (existingCard is null)
            {
                db.Cards.Add(new Card.Api.Entities.Card
                {
                    CardNum = src.CardNum,
                    AcctId = src.AcctId,
                    CvvCd = src.CvvCd,
                    EmbossedName = src.EmbossedName,
                    ExpirationDate = src.ExpirationDate,
                    ActiveStatus = src.ActiveStatus
                });
                cardAcctByNum[src.CardNum] = src.AcctId;

                if (options.ProjectionMode == SeedProjectionMode.Outbox)
                {
                    db.EnqueueOutbox(new CardUpserted(
                        src.CardNum,
                        src.AcctId,
                        src.EmbossedName,
                        src.ExpirationDate,
                        src.ActiveStatus)
                    {
                        OccurredAt = dataset.SeedTimestamp
                    });
                }
            }
            else
            {
                cardAcctByNum[src.CardNum] = existingCard.AcctId;
            }
        }

        foreach (var src in dataset.CardXrefs)
        {
            if (cardAcctByNum.TryGetValue(src.CardNum, out var actualAcctId) && actualAcctId != src.AcctId)
            {
                continue;
            }

            var exists = await db.CardXrefs.AnyAsync(x => x.CardNum == src.CardNum, cancellationToken);
            if (!exists)
            {
                db.CardXrefs.Add(new CardXref
                {
                    CardNum = src.CardNum,
                    CustId = src.CustId,
                    AcctId = src.AcctId
                });

                if (options.ProjectionMode == SeedProjectionMode.Outbox)
                {
                    db.EnqueueOutbox(new CardXrefUpserted(src.CardNum, src.CustId, src.AcctId)
                    {
                        OccurredAt = dataset.SeedTimestamp
                    });
                }
            }
        }

        if (options.ProjectionMode == SeedProjectionMode.Direct)
        {
            foreach (var evt in dataset.ToAccountUpsertedEvents())
            {
                var exists = await db.AccountProjections.AnyAsync(a => a.AcctId == evt.AcctId, cancellationToken);
                if (!exists)
                {
                    db.AccountProjections.Add(AccountProjection.FromEvent(evt));
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var cardCount = await db.Cards.CountAsync(cancellationToken);
        var xrefCount = await db.CardXrefs.CountAsync(cancellationToken);
        var acctProjCount = await db.AccountProjections.CountAsync(cancellationToken);

        var expected = new Dictionary<string, int>
        {
            ["cards"] = dataset.Cards.Count,
            ["card_xref"] = dataset.CardXrefs.Count
        };
        if (options.ProjectionMode == SeedProjectionMode.Direct)
        {
            expected["account_projection"] = dataset.Accounts.Count;
        }

        return new ServiceSeedResult(
            ServiceName,
            new Dictionary<string, int>
            {
                ["cards"] = cardCount,
                ["card_xref"] = xrefCount,
                ["account_projection"] = acctProjCount
            },
            expected);
    }
}
