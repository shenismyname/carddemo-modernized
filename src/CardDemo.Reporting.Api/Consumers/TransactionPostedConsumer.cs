using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class TransactionPostedConsumer(
    ReportingDbContext db,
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

        var tranId = evt.TranId.Trim();
        var cardNum = evt.CardNum.Trim();
        var typeCd = evt.TypeCd.Trim();
        var custId = await db.DimCards.AsNoTracking()
            .Where(c => c.CardNum == cardNum)
            .Select(c => c.CustId)
            .FirstOrDefaultAsync(ct);

        var fact = await db.FactTransactions.FirstOrDefaultAsync(f => f.TranId == tranId, ct);
        if (fact is null)
        {
            db.FactTransactions.Add(new FactTransaction
            {
                TranId = tranId,
                TypeCd = typeCd,
                CatCd = evt.CatCd,
                Amt = evt.Amt,
                CardNum = cardNum,
                AcctId = evt.AcctId,
                CustId = custId,
                MerchantId = evt.MerchantId,
                MerchantName = evt.MerchantName?.Trim(),
                MerchantCity = evt.MerchantCity?.Trim(),
                MerchantZip = evt.MerchantZip?.Trim(),
                OrigTs = evt.OrigTs.ToUniversalTime(),
                EventSource = "transaction.posted"
            });
        }
        else
        {
            fact.TypeCd = typeCd;
            fact.CatCd = evt.CatCd;
            fact.Amt = evt.Amt;
            fact.CardNum = cardNum;
            fact.AcctId = evt.AcctId;
            fact.CustId = custId ?? fact.CustId;
            fact.MerchantId = evt.MerchantId;
            fact.MerchantName = evt.MerchantName?.Trim();
            fact.MerchantCity = evt.MerchantCity?.Trim();
            fact.MerchantZip = evt.MerchantZip?.Trim();
            fact.OrigTs = evt.OrigTs.ToUniversalTime();
            fact.EventSource = "transaction.posted";
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
