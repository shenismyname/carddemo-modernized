using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class AccountCustomerUpsertedConsumer(
    ReportingDbContext db,
    IInboxStore inboxStore,
    ILogger<AccountCustomerUpsertedConsumer> logger) : IConsumer<AccountCustomerUpserted>
{
    public async Task Consume(ConsumeContext<AccountCustomerUpserted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate account.customer.upserted event {EventId}.", evt.EventId);
            return;
        }

        var customer = await db.DimCustomers.FirstOrDefaultAsync(c => c.CustId == evt.CustId, ct);
        if (customer is null)
        {
            db.DimCustomers.Add(new DimCustomer
            {
                CustId = evt.CustId,
                FirstName = evt.FirstName.Trim(),
                MiddleName = evt.MiddleName?.Trim(),
                LastName = evt.LastName.Trim(),
                AddrLine1 = evt.AddrLine1?.Trim(),
                AddrLine2 = evt.AddrLine2?.Trim(),
                AddrLine3 = evt.AddrLine3?.Trim(),
                StateCd = evt.StateCd?.Trim(),
                CountryCd = evt.CountryCd?.Trim(),
                Zip = evt.Zip?.Trim(),
                SsnMasked = evt.SsnMasked?.Trim(),
                FicoScore = evt.FicoScore,
                UpdatedAt = evt.OccurredAt.ToUniversalTime()
            });
        }
        else
        {
            customer.FirstName = evt.FirstName.Trim();
            customer.MiddleName = evt.MiddleName?.Trim();
            customer.LastName = evt.LastName.Trim();
            customer.AddrLine1 = evt.AddrLine1?.Trim();
            customer.AddrLine2 = evt.AddrLine2?.Trim();
            customer.AddrLine3 = evt.AddrLine3?.Trim();
            customer.StateCd = evt.StateCd?.Trim();
            customer.CountryCd = evt.CountryCd?.Trim();
            customer.Zip = evt.Zip?.Trim();
            customer.SsnMasked = evt.SsnMasked?.Trim();
            customer.FicoScore = evt.FicoScore;
            customer.UpdatedAt = evt.OccurredAt.ToUniversalTime();
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
