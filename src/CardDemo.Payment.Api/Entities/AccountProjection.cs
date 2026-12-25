namespace CardDemo.Payment.Api.Entities;

public sealed class AccountProjection
{
    public long AcctId { get; set; }
    public char Status { get; set; } = 'Y';
    public decimal CurrBal { get; set; }
    public string? PendingPaymentTranId { get; set; }
    public decimal PendingPaymentAmount { get; set; }
    public DateTimeOffset? LastEventOccurredAt { get; set; }
}
