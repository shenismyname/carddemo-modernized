namespace CardDemo.Transaction.Api.Entities;

public sealed class DisclosureGroup
{
    public string AcctGroupId { get; set; } = string.Empty;
    public string TypeCd { get; set; } = string.Empty;
    public int CatCd { get; set; }
    public decimal InterestRate { get; set; }
}
