using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class PaymentBillPaidConsumer(
    ReportingDbContext db,
    IInboxStore inboxStore,
    ILogger<PaymentBillPaidConsumer> logger) : IConsumer<PaymentBillPaid>
{
    public const string PaymentTypeCode = "02";
    public const int ElectronicPaymentCategoryCode = 2;
    public const string DefaultPaymentMerchantName = "BILL PAYMENT - ONLINE";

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

        var tranId = evt.TranId.Trim();
        var card = await db.DimCards.AsNoTracking()
            .Where(c => c.AcctId == evt.AcctId)
            .OrderBy(c => c.CardNum)
            .Select(c => new { c.CardNum, c.CustId })
            .FirstOrDefaultAsync(ct);

        var fact = await db.FactTransactions.FirstOrDefaultAsync(f => f.TranId == tranId, ct);
        if (fact is null)
        {
            db.FactTransactions.Add(new FactTransaction
            {
                TranId = tranId,
                TypeCd = PaymentTypeCode,
                CatCd = ElectronicPaymentCategoryCode,
                Amt = evt.Amount,
                CardNum = card?.CardNum,
                AcctId = evt.AcctId,
                CustId = card?.CustId,
                MerchantName = DefaultPaymentMerchantName,
                OrigTs = evt.PaidTs.ToUniversalTime(),
                EventSource = "payment.billpaid"
            });
        }
        else
        {
            fact.TypeCd = PaymentTypeCode;
            fact.CatCd = ElectronicPaymentCategoryCode;
            fact.Amt = evt.Amount;
            fact.CardNum ??= card?.CardNum;
            fact.AcctId = evt.AcctId;
            fact.CustId ??= card?.CustId;
            fact.MerchantName ??= DefaultPaymentMerchantName;
            fact.OrigTs = evt.PaidTs.ToUniversalTime();
            fact.EventSource = "payment.billpaid";
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
