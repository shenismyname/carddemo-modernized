namespace CardDemo.Reporting.Api.Batch;

public sealed class ReportingBatchOptions
{
    public const string SectionName = "BatchWorkers";

    public bool EnableScheduledExecution { get; set; }
    public int PollIntervalSeconds { get; set; } = 60;
    public int MonthlyStatementDayOfMonth { get; set; } = 1;
    public int MonthlyStatementHourUtc { get; set; } = 3;
}
