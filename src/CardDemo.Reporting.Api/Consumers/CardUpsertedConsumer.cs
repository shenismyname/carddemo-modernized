using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class CardUpsertedConsumer(
    ReportingDbContext db,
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
        var card = await db.DimCards.FirstOrDefaultAsync(c => c.CardNum == cardNum, ct);
        if (card is null)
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
        }
        else
        {
            if (card.AcctId != evt.AcctId)
            {
                card.CustId = null;
            }
            card.AcctId = evt.AcctId;
            card.EmbossedName = evt.EmbossedName.Trim();
            card.ExpirationDate = evt.ExpDate;
            card.ActiveStatus = char.ToUpperInvariant(evt.Status);
            card.UpdatedAt = evt.OccurredAt.ToUniversalTime();
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
