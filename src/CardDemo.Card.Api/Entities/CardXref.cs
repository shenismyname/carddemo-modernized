namespace CardDemo.Card.Api.Entities;

public sealed class CardXref
{
    public string CardNum { get; set; } = string.Empty;
    public long CustId { get; set; }
    public long AcctId { get; set; }
}
