using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Data;
using CardDemo.Payment.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Seed.Seeders;

public sealed class PaymentSeeder(PaymentDbContext db) : IServiceSeeder
{
    public string ServiceName => "carddemo_payment";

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

        foreach (var src in dataset.Payments)
        {
            var existing = await db.Payments.FirstOrDefaultAsync(p => p.PaymentId == src.PaymentId, cancellationToken);
            if (existing is null)
            {
                db.Payments.Add(new Payment.Api.Entities.Payment
                {
                    PaymentId = src.PaymentId,
                    AcctId = src.AcctId,
                    Amount = src.Amount,
                    TranId = src.TranId,
                    Status = src.Status,
                    PaidTs = src.PaidTs
                });

                if (options.ProjectionMode == SeedProjectionMode.Outbox)
                {
                    db.EnqueueOutbox(new PaymentBillPaid(src.AcctId, src.Amount, src.TranId, src.PaidTs)
                    {
                        OccurredAt = dataset.SeedTimestamp
                    });
                }
            }
            else
            {
                existing.AcctId = src.AcctId;
                existing.Amount = src.Amount;
                existing.TranId = src.TranId;
                existing.Status = src.Status;
                existing.PaidTs = src.PaidTs;
            }
        }

        if (options.ProjectionMode == SeedProjectionMode.Direct)
        {
            foreach (var evt in dataset.ToAccountUpsertedEvents())
            {
                var existing = await db.AccountProjections.FirstOrDefaultAsync(a => a.AcctId == evt.AcctId, cancellationToken);
                if (existing is null)
                {
                    db.AccountProjections.Add(AccountProjection.FromEvent(evt));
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
            await db.Database.ExecuteSqlRawAsync(SequenceSyncSql.PaymentsSequence, cancellationToken);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var actual = new Dictionary<string, int>
        {
            ["payments"] = await db.Payments.CountAsync(cancellationToken),
            ["account_projection"] = await db.AccountProjections.CountAsync(cancellationToken)
        };

        var expected = new Dictionary<string, int>
        {
            ["payments"] = dataset.Payments.Count
        };
        if (options.ProjectionMode == SeedProjectionMode.Direct)
        {
            expected["account_projection"] = dataset.Accounts.Count;
        }

        return new ServiceSeedResult(ServiceName, actual, expected);
    }
}
