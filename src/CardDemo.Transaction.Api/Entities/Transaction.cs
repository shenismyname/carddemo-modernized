namespace CardDemo.Transaction.Api.Entities;

public sealed class Transaction
{
    public string TranId { get; set; } = string.Empty;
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
    public DateTimeOffset ProcTs { get; set; }
}
