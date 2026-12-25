namespace CardDemo.Reporting.Api.Entities;

public sealed class DimAccount
{
    public long AcctId { get; set; }
    public char ActiveStatus { get; set; }
    public decimal CurrBal { get; set; }
    public decimal CreditLimit { get; set; }
    public string? GroupId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
