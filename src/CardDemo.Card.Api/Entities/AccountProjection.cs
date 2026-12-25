using CardDemo.Contracts.Events;

namespace CardDemo.Card.Api.Entities;

public sealed class AccountProjection
{
    private AccountProjection()
    {
    }

    public long AcctId { get; private set; }
    public char Status { get; private set; } = 'Y';
    public string? GroupId { get; private set; }
    public DateTimeOffset? LastEventOccurredAt { get; private set; }

    public static AccountProjection FromEvent(AccountUpserted evt) =>
        new()
        {
            AcctId = evt.AcctId,
            Status = char.ToUpperInvariant(evt.Status),
            GroupId = string.IsNullOrWhiteSpace(evt.GroupId) ? null : evt.GroupId.Trim(),
            LastEventOccurredAt = evt.OccurredAt
        };

    public bool Apply(AccountUpserted evt)
    {
        if (LastEventOccurredAt.HasValue && evt.OccurredAt < LastEventOccurredAt.Value)
        {
            return false;
        }

        Status = char.ToUpperInvariant(evt.Status);
        GroupId = string.IsNullOrWhiteSpace(evt.GroupId) ? null : evt.GroupId.Trim();
        LastEventOccurredAt = evt.OccurredAt;
        return true;
    }
}
