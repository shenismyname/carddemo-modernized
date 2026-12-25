using System.Globalization;
using CardDemo.Contracts;
using CardDemo.Transaction.Api.Batch;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Dtos;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Endpoints;

public sealed record StagePendingTransactionItem(
    string? TranId,
    string TypeCd,
    int CatCd,
    string? Source,
    string? Description,
    decimal Amt,
    long? MerchantId,
    string? MerchantName,
    string? MerchantCity,
    string? MerchantZip,
    string CardNum,
    DateTimeOffset? OrigTs);

public sealed record StagePendingTransactionsRequest(
    DateOnly RunDate,
    IReadOnlyList<StagePendingTransactionItem> Transactions);

public sealed record TriggerPostTranRequest(DateOnly RunDate);

public sealed record TriggerIntCalcRequest(string Period);

public static class BatchEndpoints
{
    public static RouteGroupBuilder MapTransactionBatchEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/batch")
            .WithTags("Batch Workers")
            .RequireAuthorization(CardDemoPolicies.AdminOnly);

        group.MapPost("/pending-transactions", StagePendingTransactionsAsync);
        group.MapPost("/posttran", TriggerPostTranAsync);
        group.MapPost("/intcalc", TriggerIntCalcAsync);
        group.MapGet("/runs", ListBatchRunsAsync);
        group.MapGet("/rejected-transactions", ListRejectedTransactionsAsync);

        return group;
    }

    private static async Task<IResult> StagePendingTransactionsAsync(
        StagePendingTransactionsRequest request,
        TransactionDbContext db,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        if (request.Transactions is null || request.Transactions.Count == 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["transactions"] = ["At least one pending transaction is required."]
            });
        }

        var runKey = request.RunDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var alreadyPosted = await db.BatchJobRuns
            .AsNoTracking()
            .AnyAsync(
                r => r.JobName == BatchJobNames.PostTran
                    && r.RunKey == runKey
                    && (r.Status == BatchRunStatus.Completed || r.Status == BatchRunStatus.CompletedWithRejects),
                ct);
        if (alreadyPosted)
        {
            return Results.Conflict(new
            {
                message = $"Daily posting for runDate '{runKey}' has already completed; cannot stage late transactions for a closed posting date."
            });
        }

        var now = timeProvider.GetUtcNow();
        var staged = new List<Guid>(request.Transactions.Count);

        foreach (var item in request.Transactions)
        {
            var id = Guid.NewGuid();
            db.PendingBatchTransactions.Add(new PendingBatchTransaction
            {
                Id = id,
                RunDate = request.RunDate,
                TranId = string.IsNullOrWhiteSpace(item.TranId) ? null : item.TranId.Trim(),
                TypeCd = TransactionValidator.NormalizeTypeCd(item.TypeCd),
                CatCd = item.CatCd,
                Source = string.IsNullOrWhiteSpace(item.Source) ? "Batch" : item.Source.Trim(),
                Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(),
                Amt = TransactionValidator.RoundMoney(item.Amt),
                MerchantId = item.MerchantId,
                MerchantName = string.IsNullOrWhiteSpace(item.MerchantName) ? null : item.MerchantName.Trim(),
                MerchantCity = string.IsNullOrWhiteSpace(item.MerchantCity) ? null : item.MerchantCity.Trim(),
                MerchantZip = string.IsNullOrWhiteSpace(item.MerchantZip) ? null : item.MerchantZip.Trim(),
                CardNum = item.CardNum.Trim(),
                OrigTs = (item.OrigTs ?? now).ToUniversalTime(),
                Status = PendingTransactionStatus.Pending
            });
            staged.Add(id);
        }

        await db.SaveChangesAsync(ct);

        return Results.Created(
            $"/api/batch/pending-transactions?runDate={request.RunDate:yyyy-MM-dd}",
            new { runDate = request.RunDate, stagedCount = staged.Count, ids = staged });
    }

    private static async Task<IResult> TriggerPostTranAsync(
        TriggerPostTranRequest request,
        DailyPostingJob postingJob,
        CancellationToken ct)
    {
        var result = await postingJob.RunAsync(request.RunDate, ct);
        return Results.Ok(result);
    }

    private static async Task<IResult> TriggerIntCalcAsync(
        TriggerIntCalcRequest request,
        InterestCalculationJob interestJob,
        CancellationToken ct)
    {
        if (!InterestCalculationJob.TryParsePeriod(request.Period, out _, out _))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["period"] = ["'period' must be in YYYY-MM format (e.g. 2026-12)."]
            });
        }

        var result = await interestJob.RunAsync(request.Period, ct);
        return Results.Ok(result);
    }

    private static async Task<IResult> ListBatchRunsAsync(
        TransactionDbContext db,
        string? jobName = null,
        CancellationToken ct = default)
    {
        IQueryable<BatchJobRun> query = db.BatchJobRuns.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(jobName))
        {
            var normalized = jobName.Trim().ToUpperInvariant();
            query = query.Where(r => r.JobName == normalized);
        }

        var runs = await query
            .OrderByDescending(r => r.StartedAt)
            .Take(100)
            .ToListAsync(ct);

        return Results.Ok(runs);
    }

    private static async Task<IResult> ListRejectedTransactionsAsync(
        TransactionDbContext db,
        DateOnly? runDate = null,
        CancellationToken ct = default)
    {
        IQueryable<RejectedTransaction> query = db.RejectedTransactions.AsNoTracking();

        if (runDate.HasValue)
        {
            query = query.Where(r => r.RunDate == runDate.Value);
        }

        var items = await query
            .OrderByDescending(r => r.RejectedAt)
            .Take(200)
            .ToListAsync(ct);

        return Results.Ok(items);
    }
}
