using CardDemo.BuildingBlocks.Caching;
using CardDemo.Contracts;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Dtos;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Endpoints;

public static class TransactionReferenceEndpoints
{
    public static readonly TimeSpan ReferenceCacheTtl = TimeSpan.FromHours(1);

    public static RouteGroupBuilder MapTransactionReferenceEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/transactions")
            .WithTags("TransactionReference")
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapGet("/types", ListTranTypesAsync);
        group.MapGet("/types/{typeCd}", GetTranTypeAsync);
        group.MapPut("/types/{typeCd}", UpsertTranTypeAsync)
            .RequireAuthorization(CardDemoPolicies.AdminOnly);

        group.MapGet("/categories", ListTranCategoriesAsync);
        group.MapGet("/types/{typeCd}/categories", ListTranCategoriesByTypeAsync);
        group.MapGet("/types/{typeCd}/categories/{catCd:int}", GetTranCategoryAsync);
        group.MapPut("/types/{typeCd}/categories/{catCd:int}", UpsertTranCategoryAsync)
            .RequireAuthorization(CardDemoPolicies.AdminOnly);

        return group;
    }

    internal static Task<TranTypeResponse?> GetCachedTranTypeAsync(
        string typeCd,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
        return cache.GetOrSetAsync(
            CacheKeys.TranType(normalized),
            async token =>
            {
                var entity = await db.TranTypes.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.TypeCd == normalized, token);
                return entity is null ? null : TranTypeResponse.FromEntity(entity);
            },
            ReferenceCacheTtl,
            ct);
    }

    internal static Task<TranCategoryResponse?> GetCachedTranCategoryAsync(
        string typeCd,
        int catCd,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
        return cache.GetOrSetAsync(
            CacheKeys.TranCat(normalized, catCd),
            async token =>
            {
                var entity = await db.TranCategories.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.TypeCd == normalized && c.CatCd == catCd, token);
                return entity is null ? null : TranCategoryResponse.FromEntity(entity);
            },
            ReferenceCacheTtl,
            ct);
    }

    private static async Task<IResult> ListTranTypesAsync(
        TransactionDbContext db,
        CancellationToken ct)
    {
        var items = await db.TranTypes.AsNoTracking()
            .OrderBy(t => t.TypeCd)
            .Select(t => TranTypeResponse.FromEntity(t))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static async Task<IResult> GetTranTypeAsync(
        string typeCd,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
        var item = await GetCachedTranTypeAsync(normalized, db, cache, ct);
        return item is null
            ? Results.NotFound(new { error = $"Transaction type '{normalized}' not found." })
            : Results.Ok(item);
    }

    private static async Task<IResult> UpsertTranTypeAsync(
        string typeCd,
        UpsertTranTypeRequest request,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
        var errors = TransactionValidator.ValidateType(normalized, request.Description);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var description = request.Description.Trim();
        var existing = await db.TranTypes.FirstOrDefaultAsync(t => t.TypeCd == normalized, ct);
        var isNew = existing is null;
        if (existing is null)
        {
            existing = new TranType
            {
                TypeCd = normalized,
                Description = description
            };
            db.TranTypes.Add(existing);
        }
        else
        {
            existing.Description = description;
        }

        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(CacheKeys.TranType(normalized), ct);

        var response = TranTypeResponse.FromEntity(existing);
        return isNew
            ? Results.Created($"/api/transactions/types/{normalized}", response)
            : Results.Ok(response);
    }

    private static async Task<IResult> ListTranCategoriesAsync(
        TransactionDbContext db,
        string? typeCd = null,
        CancellationToken ct = default)
    {
        IQueryable<TranCategory> query = db.TranCategories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(typeCd))
        {
            var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
            query = query.Where(c => c.TypeCd == normalized);
        }

        var items = await query
            .OrderBy(c => c.TypeCd)
            .ThenBy(c => c.CatCd)
            .Select(c => TranCategoryResponse.FromEntity(c))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static Task<IResult> ListTranCategoriesByTypeAsync(
        string typeCd,
        TransactionDbContext db,
        CancellationToken ct) =>
        ListTranCategoriesAsync(db, typeCd, ct);

    private static async Task<IResult> GetTranCategoryAsync(
        string typeCd,
        int catCd,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
        var item = await GetCachedTranCategoryAsync(normalized, catCd, db, cache, ct);
        return item is null
            ? Results.NotFound(new { error = $"Transaction category '{normalized}/{catCd}' not found." })
            : Results.Ok(item);
    }

    private static async Task<IResult> UpsertTranCategoryAsync(
        string typeCd,
        int catCd,
        UpsertTranCategoryRequest request,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
        var errors = TransactionValidator.ValidateCategory(normalized, catCd, request.Description);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (!await db.TranTypes.AnyAsync(t => t.TypeCd == normalized, ct))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["typeCd"] = [$"Transaction type '{normalized}' does not exist."]
            });
        }

        var description = request.Description.Trim();
        var existing = await db.TranCategories
            .FirstOrDefaultAsync(c => c.TypeCd == normalized && c.CatCd == catCd, ct);
        var isNew = existing is null;
        if (existing is null)
        {
            existing = new TranCategory
            {
                TypeCd = normalized,
                CatCd = catCd,
                Description = description
            };
            db.TranCategories.Add(existing);
        }
        else
        {
            existing.Description = description;
        }

        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(CacheKeys.TranCat(normalized, catCd), ct);

        var response = TranCategoryResponse.FromEntity(existing);
        return isNew
            ? Results.Created($"/api/transactions/types/{normalized}/categories/{catCd}", response)
            : Results.Ok(response);
    }
}
