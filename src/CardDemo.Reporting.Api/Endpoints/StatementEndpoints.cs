using System.Globalization;
using System.Text.RegularExpressions;
using CardDemo.Contracts;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Dtos;
using CardDemo.Reporting.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Endpoints;

public static partial class StatementEndpoints
{
    public static RouteGroupBuilder MapStatementEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/statements")
            .WithTags("Statements")
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapGet("/", ListStatementsAsync);
        group.MapGet("/{statementId:guid}", GetStatementAsync);

        return group;
    }

    private static async Task<IResult> ListStatementsAsync(
        ReportingDbContext db,
        long? acctId = null,
        string? period = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        string? normalizedPeriod = null;
        if (!string.IsNullOrWhiteSpace(period))
        {
            normalizedPeriod = period.Trim();
            if (!IsValidPeriod(normalizedPeriod))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["period"] = ["'period' must be in YYYY-MM format (e.g. 2026-12)."]
                });
            }
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Statement> query = db.Statements.AsNoTracking();

        if (acctId.HasValue)
        {
            query = query.Where(s => s.AcctId == acctId.Value);
        }

        if (normalizedPeriod is not null)
        {
            query = query.Where(s => s.Period == normalizedPeriod);
        }

        var total = await query.CountAsync(ct);
        var entities = await query
            .OrderByDescending(s => s.Period)
            .ThenBy(s => s.AcctId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var acctIds = entities.Select(s => s.AcctId).Distinct().ToList();
        var accountsById = acctIds.Count == 0
            ? new Dictionary<long, DimAccount>()
            : await db.DimAccounts.AsNoTracking()
                .Where(a => acctIds.Contains(a.AcctId))
                .ToDictionaryAsync(a => a.AcctId, ct);

        var items = entities
            .Select(s =>
            {
                accountsById.TryGetValue(s.AcctId, out var account);
                return StatementResponse.FromEntity(s, account);
            })
            .ToList();

        return Results.Ok(new PagedResponse<StatementResponse>(items, page, pageSize, total));
    }

    private static async Task<IResult> GetStatementAsync(
        Guid statementId,
        ReportingDbContext db,
        CancellationToken ct = default)
    {
        var entity = await db.Statements.AsNoTracking()
            .FirstOrDefaultAsync(s => s.StatementId == statementId, ct);

        if (entity is null)
        {
            return Results.NotFound(new { error = $"Statement '{statementId}' not found." });
        }

        var account = await db.DimAccounts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.AcctId == entity.AcctId, ct);

        return Results.Ok(StatementResponse.FromEntity(entity, account));
    }

    private static bool IsValidPeriod(string period)
    {
        if (!PeriodRegex().IsMatch(period))
        {
            return false;
        }

        return DateOnly.TryParseExact(
            $"{period}-01",
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out _);
    }

    [GeneratedRegex(@"^\d{4}-\d{2}$")]
    private static partial Regex PeriodRegex();
}
