namespace CardDemo.Reporting.Api.Entities;

public sealed class Statement
{
    public Guid StatementId { get; set; }
    public long AcctId { get; set; }
    public string Period { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal OpeningBal { get; set; }
    public decimal ClosingBal { get; set; }
    public decimal TotalDebits { get; set; }
    public decimal TotalCredits { get; set; }
    public int TranCount { get; set; }
    public string? StatementUrl { get; set; }
    public string? PlainTextContent { get; set; }
    public string? HtmlContent { get; set; }
    public DateTimeOffset GeneratedAt { get; set; }
}
