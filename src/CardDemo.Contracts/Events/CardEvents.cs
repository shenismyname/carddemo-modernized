namespace CardDemo.Contracts.Events;

[EventType("card.card.upserted")]
public sealed record CardUpserted(
    string CardNum,
    long AcctId,
    string EmbossedName,
    DateOnly ExpDate,
    char Status) : EventBase;

[EventType("card.xref.upserted")]
public sealed record CardXrefUpserted(
    string CardNum,
    long CustId,
    long AcctId) : EventBase;
