using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Consumers;

public sealed class AccountUpsertedConsumer(
    TransactionDbContext db,
    IInboxStore inboxStore,
    ILogger<AccountUpsertedConsumer> logger) : IConsumer<AccountUpserted>
{
    public async Task Consume(ConsumeContext<AccountUpserted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate account.account.upserted event {EventId}.", evt.EventId);
            return;
        }

        var projection = isRelational
            ? await db.AccountProjections
                .FromSqlInterpolated($"SELECT * FROM account_projection WHERE acct_id = {evt.AcctId} FOR UPDATE")
                .FirstOrDefaultAsync(ct)
            : await db.AccountProjections.FirstOrDefaultAsync(p => p.AcctId == evt.AcctId, ct);

        if (projection is null)
        {
            db.AccountProjections.Add(AccountProjection.FromEvent(evt));
        }
        else if (!projection.Apply(evt))
        {
            logger.LogDebug(
                "Ignoring out-of-order account.account.upserted event {EventId} ({OccurredAt}) for account {AcctId}; latest applied is {Latest}.",
                evt.EventId,
                evt.OccurredAt,
                evt.AcctId,
                projection.LastEventOccurredAt);
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
