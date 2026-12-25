namespace CardDemo.Transaction.Api.Entities;

public sealed class TranCatBal
{
    public long AcctId { get; set; }
    public string TypeCd { get; set; } = string.Empty;
    public int CatCd { get; set; }
    public decimal Balance { get; set; }
}
