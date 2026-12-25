using System.Globalization;
using CardDemo.Contracts;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Dtos;
using CardDemo.Reporting.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Endpoints;

public static class ReportEndpoints
{
    public static RouteGroupBuilder MapReportEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/reports")
            .WithTags("Reports")
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapGet("/transactions", GetTransactionReportAsync);

        return group;
    }

    private static async Task<IResult> GetTransactionReportAsync(
        ReportingDbContext db,
        TimeProvider? timeProvider = null,
        string? preset = null,
        string? from = null,
        string? to = null,
        long? acctId = null,
        string? cardNum = null,
        string? typeCd = null,
        int? catCd = null,
        string? groupBy = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var nowUtc = (timeProvider ?? TimeProvider.System).GetUtcNow();

        var normalizedPreset = string.IsNullOrWhiteSpace(preset)
            ? null
            : preset.Trim().ToLowerInvariant();

        string reportType;
        DateTimeOffset? fromUtc = null;
        DateTimeOffset? toUtc = null;

        if (normalizedPreset is not null &&
            normalizedPreset is not ("monthly" or "yearly" or "custom"))
        {
            errors["preset"] = ["Preset must be 'monthly', 'yearly', or 'custom'."];
            return Results.ValidationProblem(errors);
        }

        var hasFrom = !string.IsNullOrWhiteSpace(from);
        var hasTo = !string.IsNullOrWhiteSpace(to);

        if (normalizedPreset == "monthly" || (normalizedPreset is null && !hasFrom && !hasTo))
        {
            reportType = "monthly";
            var firstDay = new DateOnly(nowUtc.Year, nowUtc.Month, 1);
            var lastDay = new DateOnly(nowUtc.Year, nowUtc.Month, DateTime.DaysInMonth(nowUtc.Year, nowUtc.Month));
            fromUtc = StartOfDayUtc(firstDay);
            toUtc = EndOfDayUtc(lastDay);
        }
        else if (normalizedPreset == "yearly")
        {
            reportType = "yearly";
            fromUtc = StartOfDayUtc(new DateOnly(nowUtc.Year, 1, 1));
            toUtc = EndOfDayUtc(new DateOnly(nowUtc.Year, 12, 31));
        }
        else
        {
            reportType = "custom";
            if (normalizedPreset == "custom" && (!hasFrom || !hasTo))
            {
                if (!hasFrom)
                {
                    errors["from"] = ["'from' is required for custom reports."];
                }
                if (!hasTo)
                {
                    errors["to"] = ["'to' is required for custom reports."];
                }
                return Results.ValidationProblem(errors);
            }

            if (hasFrom)
            {
                if (TryParseDateBound(from!, isEndOfDay: false, out var parsedFrom))
                {
                    fromUtc = parsedFrom;
                }
                else
                {
                    errors["from"] = ["'from' must be a valid ISO-8601 date (YYYY-MM-DD) or timestamp."];
                }
            }

            if (hasTo)
            {
                if (TryParseDateBound(to!, isEndOfDay: true, out var parsedTo))
                {
                    toUtc = parsedTo;
                }
                else
                {
                    errors["to"] = ["'to' must be a valid ISO-8601 date (YYYY-MM-DD) or timestamp."];
                }
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }
        }

        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
        {
            errors["from"] = ["'from' must be less than or equal to 'to'."];
            return Results.ValidationProblem(errors);
        }

        var normalizedGroupBy = string.IsNullOrWhiteSpace(groupBy)
            ? "account"
            : groupBy.Trim().ToLowerInvariant();
        if (normalizedGroupBy is not ("account" or "card" or "type" or "none"))
        {
            errors["groupBy"] = ["'groupBy' must be 'account', 'card', 'type', or 'none'."];
            return Results.ValidationProblem(errors);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<FactTransaction> query = db.FactTransactions.AsNoTracking();

        if (fromUtc.HasValue)
        {
            query = query.Where(f => f.OrigTs >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(f => f.OrigTs <= toUtc.Value);
        }

        if (acctId.HasValue)
        {
            query = query.Where(f => f.AcctId == acctId.Value);
        }

        if (!string.IsNullOrWhiteSpace(cardNum))
        {
            var normalizedCard = cardNum.Trim();
            query = query.Where(f => f.CardNum == normalizedCard);
        }

        if (!string.IsNullOrWhiteSpace(typeCd))
        {
            var normalizedType = typeCd.Trim();
            query = query.Where(f => f.TypeCd == normalizedType);
        }

        if (catCd.HasValue)
        {
            query = query.Where(f => f.CatCd == catCd.Value);
        }

        var totalCount = await query.CountAsync(ct);
        var totalAmount = totalCount == 0
            ? 0m
            : await query.SumAsync(f => f.Amt, ct);

        IReadOnlyList<TransactionReportGroupDto> groups = normalizedGroupBy switch
        {
            "account" => (await query
                .GroupBy(f => f.AcctId)
                .Select(g => new { Key = g.Key, Count = g.Count(), Total = g.Sum(x => x.Amt) })
                .OrderBy(g => g.Key)
                .ToListAsync(ct))
                .Select(g => new TransactionReportGroupDto(
                    g.Key.ToString(CultureInfo.InvariantCulture),
                    $"Account {g.Key}",
                    g.Count,
                    g.Total))
                .ToList(),
            "card" => (await query
                .GroupBy(f => f.CardNum ?? string.Empty)
                .Select(g => new { Key = g.Key, Count = g.Count(), Total = g.Sum(x => x.Amt) })
                .OrderBy(g => g.Key)
                .ToListAsync(ct))
                .Select(g =>
                {
                    var key = g.Key.Trim();
                    var label = string.IsNullOrEmpty(key) ? "No Card" : $"Card {key}";
                    return new TransactionReportGroupDto(key, label, g.Count, g.Total);
                })
                .ToList(),
            "type" => (await query
                .GroupBy(f => f.TypeCd)
                .Select(g => new { Key = g.Key, Count = g.Count(), Total = g.Sum(x => x.Amt) })
                .OrderBy(g => g.Key)
                .ToListAsync(ct))
                .Select(g =>
                {
                    var key = g.Key.Trim();
                    return new TransactionReportGroupDto(key, $"Type {key}", g.Count, g.Total);
                })
                .ToList(),
            _ => []
        };

        var facts = await query
            .OrderBy(f => f.OrigTs)
            .ThenBy(f => f.TranId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var acctIds = facts.Select(f => f.AcctId).Distinct().ToList();
        var cardNums = facts
            .Where(f => !string.IsNullOrWhiteSpace(f.CardNum))
            .Select(f => f.CardNum!.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var accountsById = acctIds.Count == 0
            ? new Dictionary<long, DimAccount>()
            : await db.DimAccounts.AsNoTracking()
                .Where(a => acctIds.Contains(a.AcctId))
                .ToDictionaryAsync(a => a.AcctId, ct);

        var cardsByNum = cardNums.Count == 0
            ? new Dictionary<string, DimCard>(StringComparer.Ordinal)
            : await db.DimCards.AsNoTracking()
                .Where(c => cardNums.Contains(c.CardNum))
                .ToDictionaryAsync(c => c.CardNum.Trim(), StringComparer.Ordinal, ct);

        var custIds = facts
            .Select(f => f.CustId ?? (f.CardNum is not null && cardsByNum.TryGetValue(f.CardNum.Trim(), out var card) ? card.CustId : null))
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var customersById = custIds.Count == 0
            ? new Dictionary<long, DimCustomer>()
            : await db.DimCustomers.AsNoTracking()
                .Where(c => custIds.Contains(c.CustId))
                .ToDictionaryAsync(c => c.CustId, ct);

        var items = facts
            .Select(f =>
            {
                accountsById.TryGetValue(f.AcctId, out var account);
                DimCard? card = null;
                if (!string.IsNullOrWhiteSpace(f.CardNum))
                {
                    cardsByNum.TryGetValue(f.CardNum.Trim(), out card);
                }

                var resolvedCustId = f.CustId ?? card?.CustId;
                DimCustomer? customer = null;
                if (resolvedCustId.HasValue)
                {
                    customersById.TryGetValue(resolvedCustId.Value, out customer);
                }

                return TransactionReportItemDto.FromEntity(f, account, card, customer);
            })
            .ToList();

        return Results.Ok(new TransactionReportResponse(
            reportType,
            fromUtc,
            toUtc,
            page,
            pageSize,
            totalCount,
            totalAmount,
            groups,
            items));
    }

    private static DateTimeOffset StartOfDayUtc(DateOnly date) =>
        new(date.Year, date.Month, date.Day, 0, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset EndOfDayUtc(DateOnly date) =>
        new DateTimeOffset(date.Year, date.Month, date.Day, 23, 59, 59, 999, TimeSpan.Zero).AddTicks(9999);

    private static bool TryParseDateBound(string raw, bool isEndOfDay, out DateTimeOffset result)
    {
        var trimmed = raw.Trim();
        if (DateOnly.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateOnly))
        {
            result = isEndOfDay ? EndOfDayUtc(dateOnly) : StartOfDayUtc(dateOnly);
            return true;
        }

        if (DateTimeOffset.TryParse(
            trimmed,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var dto))
        {
            result = dto.ToUniversalTime();
            return true;
        }

        result = default;
        return false;
    }
}
