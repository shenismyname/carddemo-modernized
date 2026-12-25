namespace CardDemo.Reporting.Api.Entities;

public sealed class DimCard
{
    public string CardNum { get; set; } = string.Empty;
    public long AcctId { get; set; }
    public long? CustId { get; set; }
    public string? EmbossedName { get; set; }
    public DateOnly? ExpirationDate { get; set; }
    public char? ActiveStatus { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
