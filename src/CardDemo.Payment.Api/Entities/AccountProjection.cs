namespace CardDemo.Payment.Api.Entities;

public sealed class AccountProjection
{
    public long AcctId { get; set; }
    public char Status { get; set; } = 'Y';
    public decimal CurrBal { get; set; }
    public DateTimeOffset? LastEventOccurredAt { get; set; }
}
