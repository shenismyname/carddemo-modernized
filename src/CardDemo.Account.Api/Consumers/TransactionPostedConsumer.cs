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
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate transaction.posted event {EventId}.", evt.EventId);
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
                "Account {AcctId} not found when applying transaction.posted {TranId} (event {EventId}).",
                evt.AcctId,
                evt.TranId,
                evt.EventId);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return;
        }

        // Matches legacy CBTRN02C 2800-UPDATE-ACCOUNT-REC balance and cycle bucket rules.
        var amount = AccountValidator.RoundMoney(evt.Amt);
        account.CurrBal = AccountValidator.RoundMoney(account.CurrBal + amount);
        if (amount >= 0)
        {
            account.CurrCycCredit = AccountValidator.RoundMoney(account.CurrCycCredit + amount);
        }
        else
        {
            account.CurrCycDebit = AccountValidator.RoundMoney(account.CurrCycDebit + amount);
        }

        db.EnqueueOutbox(AccountResponse.ToUpsertedEvent(account));
        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        await cache.RemoveAsync(CacheKeys.Account(account.AcctId), ct);
    }
}
