using CardDemo.Contracts;
using CardDemo.Reporting.Api.Batch;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Endpoints;

public sealed record TriggerStatementGenerationRequest(string Period);

public static class BatchEndpoints
{
    public static RouteGroupBuilder MapReportingBatchEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/batch")
            .WithTags("Batch Workers")
            .RequireAuthorization(CardDemoPolicies.AdminOnly);

        group.MapPost("/statements", TriggerStatementGenerationAsync);
        group.MapGet("/runs", ListBatchRunsAsync);

        return group;
    }

    private static async Task<IResult> TriggerStatementGenerationAsync(
        TriggerStatementGenerationRequest request,
        StatementGenerationJob statementJob,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        if (!StatementGenerationJob.TryParsePeriod(request.Period, out var year, out var month))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["period"] = ["'period' must be in YYYY-MM format (e.g. 2026-12)."]
            });
        }

        var now = timeProvider.GetUtcNow();
        var requestedMonth = new DateOnly(year, month, 1);
        var currentMonth = new DateOnly(now.Year, now.Month, 1);
        if (requestedMonth >= currentMonth)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["period"] = [$"Billing period '{request.Period}' is still open; statements can only be finalized for closed past months."]
            });
        }

        var result = await statementJob.RunAsync(request.Period, ct);
        return Results.Ok(result);
    }

    private static async Task<IResult> ListBatchRunsAsync(
        ReportingDbContext db,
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
}
