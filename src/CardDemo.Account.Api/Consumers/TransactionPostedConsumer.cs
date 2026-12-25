using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Account.Api.Consumers;

public sealed class TransactionPostedConsumer(
    AccountDbContext db,
    IInboxStore inboxStore,
    ICacheService cache,
    ILogger<TransactionPostedConsumer> logger) : IConsumer<TransactionPosted>
{
    public async Task Consume(ConsumeContext<TransactionPosted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate transaction.posted event {EventId}.", evt.EventId);
            return;
        }

        var account = await db.Accounts.FirstOrDefaultAsync(a => a.AcctId == evt.AcctId, ct);
        if (account is null)
        {
            logger.LogWarning(
                "Account {AcctId} not found when applying transaction.posted {TranId} (event {EventId}).",
                evt.AcctId,
                evt.TranId,
                evt.EventId);
            return;
        }

        // Matches legacy CBTRN02C 2800-UPDATE-ACCOUNT-REC balance and cycle bucket rules.
        account.CurrBal += evt.Amt;
        if (evt.Amt >= 0)
        {
            account.CurrCycCredit += evt.Amt;
        }
        else
        {
            account.CurrCycDebit += evt.Amt;
        }

        db.EnqueueOutbox(AccountResponse.ToUpsertedEvent(account));
        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Account(account.AcctId), ct);
    }
}
