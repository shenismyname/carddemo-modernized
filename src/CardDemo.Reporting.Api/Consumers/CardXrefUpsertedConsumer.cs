using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class CardXrefUpsertedConsumer(
    ReportingDbContext db,
    IInboxStore inboxStore,
    ILogger<CardXrefUpsertedConsumer> logger) : IConsumer<CardXrefUpserted>
{
    public async Task Consume(ConsumeContext<CardXrefUpserted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate card.xref.upserted event {EventId}.", evt.EventId);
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
                CustId = evt.CustId,
                UpdatedAt = evt.OccurredAt.ToUniversalTime()
            });
        }
        else
        {
            card.AcctId = evt.AcctId;
            card.CustId = evt.CustId;
            card.UpdatedAt = evt.OccurredAt.ToUniversalTime();
        }

        var orphanFacts = await db.FactTransactions
            .Where(f => f.CardNum == cardNum && f.CustId == null)
            .ToListAsync(ct);
        foreach (var fact in orphanFacts)
        {
            fact.CustId = evt.CustId;
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
