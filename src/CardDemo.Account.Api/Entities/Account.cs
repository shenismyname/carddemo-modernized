namespace CardDemo.Account.Api.Entities;

public sealed class Account
{
    public long AcctId { get; set; }
    public char ActiveStatus { get; set; } = 'Y';
    public decimal CurrBal { get; set; }
    public decimal CreditLimit { get; set; }
    public decimal CashCreditLimit { get; set; }
    public DateOnly? OpenDate { get; set; }
    public DateOnly? ExpirationDate { get; set; }
    public DateOnly? ReissueDate { get; set; }
    public decimal CurrCycCredit { get; set; }
    public decimal CurrCycDebit { get; set; }
    public string? AddrZip { get; set; }
    public string? GroupId { get; set; }
}
