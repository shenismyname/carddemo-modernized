namespace CardDemo.Transaction.Api.Entities;

public sealed class TranCategory
{
    public string TypeCd { get; set; } = string.Empty;
    public int CatCd { get; set; }
    public string Description { get; set; } = string.Empty;
    public TranType? TranType { get; set; }
}
