using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Data;
using CardDemo.Payment.Api.Dtos;
using CardDemo.Payment.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Payment.Api.Consumers;

public sealed class AccountUpsertedConsumer(
    PaymentDbContext db,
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

        var normalizedStatus = char.ToUpperInvariant(evt.Status);
        var roundedBal = PaymentValidator.RoundMoney(evt.CurrBal);
        var evtPaymentTranId = string.IsNullOrWhiteSpace(evt.LastPaymentTranId) ? null : evt.LastPaymentTranId.Trim();

        var projection = isRelational
            ? await db.AccountProjections
                .FromSqlInterpolated($"SELECT * FROM account_projection WHERE acct_id = {evt.AcctId} FOR UPDATE")
                .FirstOrDefaultAsync(ct)
            : await db.AccountProjections.FirstOrDefaultAsync(p => p.AcctId == evt.AcctId, ct);

        if (projection is null)
        {
            db.AccountProjections.Add(new AccountProjection
            {
                AcctId = evt.AcctId,
                Status = normalizedStatus,
                CurrBal = roundedBal,
                LastEventOccurredAt = evt.OccurredAt
            });
        }
        else if (!string.IsNullOrWhiteSpace(projection.PendingPaymentTranId) &&
                 string.Equals(evtPaymentTranId, projection.PendingPaymentTranId.Trim(), StringComparison.Ordinal))
        {
            var confirmedPendingAmount = projection.PendingPaymentAmount;
            projection.PendingPaymentTranId = null;
            projection.PendingPaymentAmount = 0m;

            if (!projection.LastEventOccurredAt.HasValue || evt.OccurredAt >= projection.LastEventOccurredAt.Value)
            {
                projection.Status = normalizedStatus;
                projection.CurrBal = roundedBal;
                projection.LastEventOccurredAt = evt.OccurredAt;
            }
            else
            {
                // A newer AccountUpserted already included this payment's deduction while we had subtracted it locally.
                projection.CurrBal = PaymentValidator.RoundMoney(projection.CurrBal + confirmedPendingAmount);
            }
        }
        else if (!projection.LastEventOccurredAt.HasValue || evt.OccurredAt >= projection.LastEventOccurredAt.Value)
        {
            projection.Status = normalizedStatus;
            projection.CurrBal = !string.IsNullOrWhiteSpace(projection.PendingPaymentTranId)
                ? PaymentValidator.RoundMoney(roundedBal - projection.PendingPaymentAmount)
                : roundedBal;
            projection.LastEventOccurredAt = evt.OccurredAt;
        }
        else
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
