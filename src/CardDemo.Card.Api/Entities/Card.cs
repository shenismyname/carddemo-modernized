namespace CardDemo.Card.Api.Entities;

public sealed class Card
{
    public string CardNum { get; set; } = string.Empty;
    public long AcctId { get; set; }
    public short CvvCd { get; set; }
    public string EmbossedName { get; set; } = string.Empty;
    public DateOnly ExpirationDate { get; set; }
    public char ActiveStatus { get; set; } = 'Y';
}
