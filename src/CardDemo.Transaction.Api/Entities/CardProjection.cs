using CardDemo.Contracts.Events;

namespace CardDemo.Transaction.Api.Entities;

public sealed class CardProjection
{
    private CardProjection()
    {
    }

    public string CardNum { get; private set; } = string.Empty;
    public long AcctId { get; private set; }
    public long CustId { get; private set; }

    public static CardProjection FromEvent(CardUpserted evt) =>
        new()
        {
            CardNum = evt.CardNum.Trim(),
            AcctId = evt.AcctId,
            CustId = 0
        };

    public static CardProjection FromEvent(CardXrefUpserted evt) =>
        new()
        {
            CardNum = evt.CardNum.Trim(),
            AcctId = evt.AcctId,
            CustId = evt.CustId
        };

    public void Apply(CardUpserted evt)
    {
        AcctId = evt.AcctId;
    }

    public void Apply(CardXrefUpserted evt)
    {
        AcctId = evt.AcctId;
        CustId = evt.CustId;
    }
}
