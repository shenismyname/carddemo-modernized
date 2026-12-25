namespace CardDemo.Payment.Api.Entities;

public sealed class Payment
{
    public Guid PaymentId { get; set; }
    public long AcctId { get; set; }
    public decimal Amount { get; set; }
    public string TranId { get; set; } = string.Empty;
    public DateTimeOffset PaidTs { get; set; }
}
