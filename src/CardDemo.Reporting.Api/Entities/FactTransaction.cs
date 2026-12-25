namespace CardDemo.Reporting.Api.Entities;

public sealed class FactTransaction
{
    public string TranId { get; set; } = string.Empty;
    public string TypeCd { get; set; } = string.Empty;
    public int CatCd { get; set; }
    public decimal Amt { get; set; }
    public string? CardNum { get; set; }
    public long AcctId { get; set; }
    public long? CustId { get; set; }
    public long? MerchantId { get; set; }
    public string? MerchantName { get; set; }
    public string? MerchantCity { get; set; }
    public string? MerchantZip { get; set; }
    public DateTimeOffset OrigTs { get; set; }
    public string EventSource { get; set; } = string.Empty;
}
