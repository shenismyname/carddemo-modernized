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
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate payment.billpaid event {EventId}.", evt.EventId);
            return;
        }

        var account = isRelational
            ? await db.Accounts
                .FromSqlInterpolated($"SELECT * FROM accounts WHERE acct_id = {evt.AcctId} FOR UPDATE")
                .FirstOrDefaultAsync(ct)
            : await db.Accounts.FirstOrDefaultAsync(a => a.AcctId == evt.AcctId, ct);

        if (account is null)
        {
            logger.LogWarning(
                "Account {AcctId} not found when applying payment.billpaid {TranId} (event {EventId}).",
                evt.AcctId,
                evt.TranId,
                evt.EventId);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return;
        }

        // Matches legacy COBIL00C balance reduction on bill payment.
        var amount = AccountValidator.RoundMoney(evt.Amount);
        account.CurrBal = AccountValidator.RoundMoney(account.CurrBal - amount);

        db.EnqueueOutbox(AccountResponse.ToUpsertedEvent(account) with { LastPaymentTranId = evt.TranId });
        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        await cache.RemoveAsync(CacheKeys.Account(account.AcctId), ct);
    }
}
