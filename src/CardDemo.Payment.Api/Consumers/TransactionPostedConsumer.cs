using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Data;
using CardDemo.Payment.Api.Dtos;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Payment.Api.Consumers;

public sealed class TransactionPostedConsumer(
    PaymentDbContext db,
    IInboxStore inboxStore,
    ILogger<TransactionPostedConsumer> logger) : IConsumer<TransactionPosted>
{
    public async Task Consume(ConsumeContext<TransactionPosted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate transaction.posted event {EventId}.", evt.EventId);
            return;
        }

        var projection = isRelational
            ? await db.AccountProjections
                .FromSqlInterpolated($"SELECT * FROM account_projection WHERE acct_id = {evt.AcctId} FOR UPDATE")
                .FirstOrDefaultAsync(ct)
            : await db.AccountProjections.FirstOrDefaultAsync(p => p.AcctId == evt.AcctId, ct);

        if (projection is null)
        {
            logger.LogWarning(
                "Account projection {AcctId} not found when applying transaction.posted {TranId} (event {EventId}).",
                evt.AcctId,
                evt.TranId,
                evt.EventId);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return;
        }

        if (projection.LastEventOccurredAt.HasValue && evt.OccurredAt < projection.LastEventOccurredAt.Value)
        {
            logger.LogDebug(
                "Ignoring older transaction.posted event {EventId} ({OccurredAt}) for account {AcctId}; authoritative account snapshot is at {Latest}.",
                evt.EventId,
                evt.OccurredAt,
                evt.AcctId,
                projection.LastEventOccurredAt);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return;
        }

        var amount = PaymentValidator.RoundMoney(evt.Amt);
        projection.CurrBal = PaymentValidator.RoundMoney(projection.CurrBal + amount);

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
