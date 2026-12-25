namespace CardDemo.Transaction.Api.Entities;

public sealed class CardProjection
{
    public string CardNum { get; set; } = string.Empty;
    public long AcctId { get; set; }
    public long CustId { get; set; }
}
