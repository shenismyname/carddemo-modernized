namespace CardDemo.Card.Api.Entities;

public sealed class AccountProjection
{
    public long AcctId { get; set; }
    public char Status { get; set; } = 'Y';
    public string? GroupId { get; set; }
    public DateTimeOffset? LastEventOccurredAt { get; set; }
}
