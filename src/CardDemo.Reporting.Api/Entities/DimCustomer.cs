namespace CardDemo.Reporting.Api.Entities;

public sealed class DimCustomer
{
    public long CustId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
    public string LastName { get; set; } = string.Empty;
    public string? AddrLine1 { get; set; }
    public string? AddrLine2 { get; set; }
    public string? AddrLine3 { get; set; }
    public string? StateCd { get; set; }
    public string? CountryCd { get; set; }
    public string? Zip { get; set; }
    public string? SsnMasked { get; set; }
    public int? FicoScore { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
