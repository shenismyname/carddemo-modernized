namespace CardDemo.Transaction.Api.Entities;

public static class PendingTransactionStatus
{
    public const string Pending = "Pending";
    public const string Posted = "Posted";
    public const string Rejected = "Rejected";
}

public sealed class PendingBatchTransaction
{
    public Guid Id { get; set; }
    public DateOnly RunDate { get; set; }
    public string? TranId { get; set; }
    public string TypeCd { get; set; } = string.Empty;
    public int CatCd { get; set; }
    public string? Source { get; set; }
    public string? Description { get; set; }
    public decimal Amt { get; set; }
    public long? MerchantId { get; set; }
    public string? MerchantName { get; set; }
    public string? MerchantCity { get; set; }
    public string? MerchantZip { get; set; }
    public string CardNum { get; set; } = string.Empty;
    public DateTimeOffset OrigTs { get; set; }
    public string Status { get; set; } = PendingTransactionStatus.Pending;
    public DateTimeOffset? ProcessedAt { get; set; }
}
