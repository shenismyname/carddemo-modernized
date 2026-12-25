namespace CardDemo.Reporting.Api.Entities;

public static class ReportingBatchJobNames
{
    public const string StatementGeneration = "CBSTM03A";
}

public static class ReportingBatchRunStatus
{
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}

public sealed class BatchJobRun
{
    public Guid Id { get; set; }
    public string JobName { get; set; } = string.Empty;
    public string RunKey { get; set; } = string.Empty;
    public string Status { get; set; } = ReportingBatchRunStatus.Completed;
    public int ProcessedCount { get; set; }
    public int RejectedCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
}
