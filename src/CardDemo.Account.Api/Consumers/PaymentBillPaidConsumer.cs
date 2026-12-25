using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Account.Api.Consumers;

public sealed class PaymentBillPaidConsumer(
    AccountDbContext db,
    IInboxStore inboxStore,
    ICacheService cache,
    ILogger<PaymentBillPaidConsumer> logger) : IConsumer<PaymentBillPaid>
{
    public async Task Consume(ConsumeContext<PaymentBillPaid> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate payment.billpaid event {EventId}.", evt.EventId);
            return;
        }

        var account = await db.Accounts.FirstOrDefaultAsync(a => a.AcctId == evt.AcctId, ct);
        if (account is null)
        {
            logger.LogWarning(
                "Account {AcctId} not found when applying payment.billpaid {TranId} (event {EventId}).",
                evt.AcctId,
                evt.TranId,
                evt.EventId);
            return;
        }

        // Matches legacy COBIL00C balance reduction on bill payment.
        account.CurrBal -= evt.Amount;

        db.EnqueueOutbox(AccountResponse.ToUpsertedEvent(account));
        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Account(account.AcctId), ct);
    }
}
