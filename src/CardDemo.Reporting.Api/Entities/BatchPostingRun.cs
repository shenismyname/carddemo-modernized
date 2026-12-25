namespace CardDemo.Reporting.Api.Entities;

public sealed class BatchPostingRun
{
    public Guid EventId { get; set; }
    public DateOnly RunDate { get; set; }
    public int TranCount { get; set; }
    public int RejectedCount { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
}
