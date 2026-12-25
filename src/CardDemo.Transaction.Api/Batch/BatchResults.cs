namespace CardDemo.Transaction.Api.Batch;

public sealed record DailyPostingResult(
    Guid? BatchRunId,
    DateOnly RunDate,
    int TranCount,
    int RejectedCount,
    bool Skipped,
    string Status);

public sealed record InterestCalculationResult(
    Guid? BatchRunId,
    string Period,
    int InterestTranCount,
    decimal TotalInterestAmount,
    bool Skipped,
    string Status);
