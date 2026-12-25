namespace CardDemo.Account.Api.Entities;

public sealed class Customer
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
    public string? Phone1 { get; set; }
    public string? Phone2 { get; set; }
    public string? Ssn { get; set; }
    public string? GovtId { get; set; }
    public DateOnly? Dob { get; set; }
    public string? EftAccountId { get; set; }
    public char? PriCardHolderInd { get; set; }
    public int? FicoScore { get; set; }
}
