namespace CardDemo.Payment.Api.Entities;

public static class PaymentStatus
{
    public const string Pending = "PENDING";
    public const string Confirmed = "CONFIRMED";
}

public sealed class Payment
{
    public Guid PaymentId { get; set; }
    public long AcctId { get; set; }
    public decimal Amount { get; set; }
    public string TranId { get; set; } = string.Empty;
    public string Status { get; set; } = PaymentStatus.Pending;
    public DateTimeOffset PaidTs { get; set; }
}
