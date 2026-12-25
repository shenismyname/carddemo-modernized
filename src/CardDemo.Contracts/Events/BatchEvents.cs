namespace CardDemo.Contracts.Events;

[EventType("batch.posting.completed")]
public sealed record BatchPostingCompleted(
    DateOnly RunDate,
    int TranCount,
    int RejectedCount) : EventBase;

[EventType("batch.statement.generated")]
public sealed record BatchStatementGenerated(
    long AcctId,
    string Period,
    string StatementUrl) : EventBase;
