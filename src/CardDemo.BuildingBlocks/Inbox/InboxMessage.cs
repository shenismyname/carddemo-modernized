namespace CardDemo.BuildingBlocks.Inbox;

public sealed class InboxMessage
{
    public Guid EventId { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
}
