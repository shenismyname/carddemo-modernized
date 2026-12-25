namespace CardDemo.Transaction.Api.Entities;

public static class BatchJobNames
{
    public const string PostTran = "POSTTRAN";
    public const string IntCalc = "INTCALC";
}

public static class BatchRunStatus
{
    public const string Completed = "Completed";
    public const string CompletedWithRejects = "CompletedWithRejects";
    public const string Failed = "Failed";
}

public sealed class BatchJobRun
{
    public Guid Id { get; set; }
    public string JobName { get; set; } = string.Empty;
    public string RunKey { get; set; } = string.Empty;
    public string Status { get; set; } = BatchRunStatus.Completed;
    public int ProcessedCount { get; set; }
    public int RejectedCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
}
