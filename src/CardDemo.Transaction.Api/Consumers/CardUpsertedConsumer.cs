using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Consumers;

public sealed class CardUpsertedConsumer(
    TransactionDbContext db,
    IInboxStore inboxStore,
    ILogger<CardUpsertedConsumer> logger) : IConsumer<CardUpserted>
{
    public async Task Consume(ConsumeContext<CardUpserted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate card.card.upserted event {EventId}.", evt.EventId);
            return;
        }

        var cardNum = evt.CardNum.Trim();
        var projection = await db.CardProjections.FirstOrDefaultAsync(c => c.CardNum == cardNum, ct);
        if (projection is null)
        {
            db.CardProjections.Add(new CardProjection
            {
                CardNum = cardNum,
                AcctId = evt.AcctId,
                CustId = 0
            });
        }
        else
        {
            projection.AcctId = evt.AcctId;
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
