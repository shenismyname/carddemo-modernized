namespace CardDemo.Transaction.Api.Batch;

public sealed class TransactionBatchOptions
{
    public const string SectionName = "BatchWorkers";

    public bool EnableScheduledExecution { get; set; }
    public int PollIntervalSeconds { get; set; } = 60;
    public int DailyPostingHourUtc { get; set; } = 1;
    public int MonthlyInterestDayOfMonth { get; set; } = 1;
    public int MonthlyInterestHourUtc { get; set; } = 2;
}
