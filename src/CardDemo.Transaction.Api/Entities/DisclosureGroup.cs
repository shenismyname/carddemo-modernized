namespace CardDemo.Transaction.Api.Entities;

public sealed class DisclosureGroup
{
    public string AcctGroupId { get; set; } = string.Empty;
    public string TranTypeCd { get; set; } = string.Empty;
    public int TranCatCd { get; set; }
    public decimal InterestRate { get; set; }
    public TranCategory? TranCategory { get; set; }
}
