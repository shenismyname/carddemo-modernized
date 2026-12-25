namespace CardDemo.Transaction.Api.Entities;

public sealed class RejectedTransaction
{
    public Guid Id { get; set; }
    public Guid BatchRunId { get; set; }
    public DateOnly RunDate { get; set; }
    public string? TranId { get; set; }
    public string CardNum { get; set; } = string.Empty;
    public string TypeCd { get; set; } = string.Empty;
    public int CatCd { get; set; }
    public decimal Amt { get; set; }
    public DateTimeOffset OrigTs { get; set; }
    public int ReasonCode { get; set; }
    public string ReasonDescription { get; set; } = string.Empty;
    public DateTimeOffset RejectedAt { get; set; }
}
