using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class AccountUpsertedConsumer(
    ReportingDbContext db,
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

        var account = await db.DimAccounts.FirstOrDefaultAsync(a => a.AcctId == evt.AcctId, ct);
        if (account is null)
        {
            db.DimAccounts.Add(new DimAccount
            {
                AcctId = evt.AcctId,
                ActiveStatus = char.ToUpperInvariant(evt.Status),
                CurrBal = evt.CurrBal,
                CreditLimit = evt.CreditLimit,
                GroupId = evt.GroupId?.Trim(),
                UpdatedAt = evt.OccurredAt.ToUniversalTime()
            });
        }
        else
        {
            account.ActiveStatus = char.ToUpperInvariant(evt.Status);
            account.CurrBal = evt.CurrBal;
            account.CreditLimit = evt.CreditLimit;
            account.GroupId = evt.GroupId?.Trim();
            account.UpdatedAt = evt.OccurredAt.ToUniversalTime();
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
