using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Dtos;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Endpoints;

public static class TransactionEndpoints
{
    public static RouteGroupBuilder MapTransactionEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/transactions")
            .WithTags("Transactions")
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapGet("/", ListTransactionsAsync);
        group.MapGet("/category-balances", ListCategoryBalancesAsync);
        group.MapGet("/{tranId}", GetTransactionAsync);
        group.MapPost("/", CreateTransactionAsync);

        return group;
    }

    private static async Task<IResult> ListTransactionsAsync(
        TransactionDbContext db,
        int page = 1,
        int pageSize = 20,
        string? tranId = null,
        string? cardNum = null,
        long? acctId = null,
        string? typeCd = null,
        int? catCd = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Entities.Transaction> query = db.Transactions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(tranId))
        {
            var normalizedTranId = tranId.Trim();
            query = query.Where(t => t.TranId.StartsWith(normalizedTranId));
        }

        if (!string.IsNullOrWhiteSpace(cardNum))
        {
            var normalizedCard = cardNum.Trim();
            query = query.Where(t => t.CardNum == normalizedCard);
        }

        if (acctId.HasValue)
        {
            var cardsForAccount = await db.CardProjections.AsNoTracking()
                .Where(c => c.AcctId == acctId.Value)
                .Select(c => c.CardNum)
                .ToListAsync(ct);

            if (cardsForAccount.Count == 0)
            {
                return Results.Ok(new PagedResponse<TransactionResponse>([], page, pageSize, 0));
            }

            query = query.Where(t => cardsForAccount.Contains(t.CardNum));
        }

        if (!string.IsNullOrWhiteSpace(typeCd))
        {
            var normalizedType = TransactionValidator.NormalizeTypeCd(typeCd);
            query = query.Where(t => t.TypeCd == normalizedType);
        }

        if (catCd.HasValue)
        {
            query = query.Where(t => t.CatCd == catCd.Value);
        }

        if (from.HasValue)
        {
            var fromUtc = from.Value.ToUniversalTime();
            query = query.Where(t => t.OrigTs >= fromUtc);
        }

        if (to.HasValue)
        {
            var toUtc = to.Value.ToUniversalTime();
            query = query.Where(t => t.OrigTs <= toUtc);
        }

        var total = await query.CountAsync(ct);
        var entities = await query
            .OrderBy(t => t.TranId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var distinctCards = entities.Select(t => t.CardNum.Trim()).Distinct(StringComparer.Ordinal).ToList();
        var cardAcctMap = distinctCards.Count == 0
            ? new Dictionary<string, long>(StringComparer.Ordinal)
            : await db.CardProjections.AsNoTracking()
                .Where(c => distinctCards.Contains(c.CardNum))
                .ToDictionaryAsync(c => c.CardNum.Trim(), c => c.AcctId, StringComparer.Ordinal, ct);

        var items = entities
            .Select(t =>
            {
                long? resolvedAcct = cardAcctMap.TryGetValue(t.CardNum.Trim(), out var id) ? id : null;
                return TransactionResponse.FromEntity(t, resolvedAcct);
            })
            .ToList();

        return Results.Ok(new PagedResponse<TransactionResponse>(items, page, pageSize, total));
    }

    private static async Task<IResult> GetTransactionAsync(
        string tranId,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalizedTranId = tranId.Trim();
        var entity = await db.Transactions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.TranId == normalizedTranId, ct);

        if (entity is null)
        {
            return Results.NotFound(new { error = $"Transaction '{normalizedTranId}' not found." });
        }

        var cardNum = entity.CardNum.Trim();
        var projection = await db.CardProjections.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CardNum == cardNum, ct);

        var tranType = await TransactionReferenceEndpoints.GetCachedTranTypeAsync(entity.TypeCd, db, cache, ct);
        var tranCat = await TransactionReferenceEndpoints.GetCachedTranCategoryAsync(entity.TypeCd, entity.CatCd, db, cache, ct);

        return Results.Ok(TransactionResponse.FromEntity(
            entity,
            projection?.AcctId,
            tranType?.Description,
            tranCat?.Description));
    }

    private static async Task<IResult> CreateTransactionAsync(
        CreateTransactionRequest request,
        TransactionDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var errors = TransactionValidator.ValidateCreate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        // Resolve CardNum and AcctId exclusively via local card_projection (matches legacy COTRN02C XREF lookup).
        CardProjection? projection;
        if (!string.IsNullOrWhiteSpace(request.CardNum))
        {
            var normalizedCard = request.CardNum.Trim();
            projection = await db.CardProjections.AsNoTracking()
                .FirstOrDefaultAsync(c => c.CardNum == normalizedCard, ct);

            if (projection is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["cardNum"] = [$"Card number '{normalizedCard}' not found in card projection."]
                });
            }

            if (request.AcctId.HasValue && projection.AcctId != request.AcctId.Value)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["acctId"] = [$"Card number '{normalizedCard}' does not belong to account {request.AcctId.Value}."]
                });
            }
        }
        else
        {
            projection = await db.CardProjections.AsNoTracking()
                .Where(c => c.AcctId == request.AcctId!.Value)
                .OrderBy(c => c.CardNum)
                .FirstOrDefaultAsync(ct);

            if (projection is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["acctId"] = [$"Account {request.AcctId!.Value} not found in card projection."]
                });
            }
        }

        var normalizedType = TransactionValidator.NormalizeTypeCd(request.TypeCd);
        var tranType = await TransactionReferenceEndpoints.GetCachedTranTypeAsync(normalizedType, db, cache, ct);
        if (tranType is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["typeCd"] = [$"Transaction type '{normalizedType}' does not exist."]
            });
        }

        var tranCat = await TransactionReferenceEndpoints.GetCachedTranCategoryAsync(normalizedType, request.CatCd, db, cache, ct);
        if (tranCat is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["catCd"] = [$"Transaction category '{normalizedType}/{request.CatCd}' does not exist."]
            });
        }

        string tranId;
        if (!string.IsNullOrWhiteSpace(request.TranId))
        {
            tranId = request.TranId.Trim();
            if (await db.Transactions.AnyAsync(t => t.TranId == tranId, ct))
            {
                return Results.Conflict(new { error = $"Transaction '{tranId}' already exists." });
            }
        }
        else
        {
            tranId = await db.NextTransactionIdAsync(ct);
        }

        var now = DateTimeOffset.UtcNow;
        var amount = TransactionValidator.RoundMoney(request.Amt!.Value);

        var entity = new Entities.Transaction
        {
            TranId = tranId,
            TypeCd = normalizedType,
            CatCd = request.CatCd,
            Source = request.Source.Trim(),
            Description = request.Description.Trim(),
            Amt = amount,
            MerchantId = request.MerchantId,
            MerchantName = NormalizeOptional(request.MerchantName),
            MerchantCity = NormalizeOptional(request.MerchantCity),
            MerchantZip = NormalizeOptional(request.MerchantZip),
            CardNum = projection.CardNum.Trim(),
            OrigTs = (request.OrigTs ?? now).ToUniversalTime(),
            ProcTs = (request.ProcTs ?? now).ToUniversalTime()
        };

        var isRelational = db.Database.IsRelational();
        await using var dbTransaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        db.Transactions.Add(entity);

        // Matches legacy CBTRN02C 2700-UPDATE-TCATBAL: atomic upsert of (acct_id, type_cd, cat_cd) balance.
        if (isRelational)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO tran_cat_bal (acct_id, type_cd, cat_cd, balance)
                VALUES ({projection.AcctId}, {normalizedType}, {request.CatCd}, {amount})
                ON CONFLICT (acct_id, type_cd, cat_cd)
                DO UPDATE SET balance = ROUND(tran_cat_bal.balance + EXCLUDED.balance, 2)
                """,
                ct);
        }
        else
        {
            var catBal = await db.TranCatBalances.FirstOrDefaultAsync(
                b => b.AcctId == projection.AcctId && b.TypeCd == normalizedType && b.CatCd == request.CatCd,
                ct);

            if (catBal is null)
            {
                db.TranCatBalances.Add(new TranCatBal
                {
                    AcctId = projection.AcctId,
                    TypeCd = normalizedType,
                    CatCd = request.CatCd,
                    Balance = amount
                });
            }
            else
            {
                catBal.Balance = TransactionValidator.RoundMoney(catBal.Balance + amount);
            }
        }

        db.EnqueueOutbox(TransactionResponse.ToPostedEvent(entity, projection.AcctId));
        await db.SaveChangesAsync(ct);

        if (dbTransaction is not null)
        {
            await dbTransaction.CommitAsync(ct);
        }

        var response = TransactionResponse.FromEntity(
            entity,
            projection.AcctId,
            tranType.Description,
            tranCat.Description);

        return Results.Created($"/api/transactions/{entity.TranId}", response);
    }

    private static async Task<IResult> ListCategoryBalancesAsync(
        TransactionDbContext db,
        long? acctId = null,
        string? typeCd = null,
        int? catCd = null,
        CancellationToken ct = default)
    {
        IQueryable<TranCatBal> query = db.TranCatBalances.AsNoTracking();

        if (acctId.HasValue)
        {
            query = query.Where(b => b.AcctId == acctId.Value);
        }

        if (!string.IsNullOrWhiteSpace(typeCd))
        {
            var normalized = TransactionValidator.NormalizeTypeCd(typeCd);
            query = query.Where(b => b.TypeCd == normalized);
        }

        if (catCd.HasValue)
        {
            query = query.Where(b => b.CatCd == catCd.Value);
        }

        var items = await query
            .OrderBy(b => b.AcctId)
            .ThenBy(b => b.TypeCd)
            .ThenBy(b => b.CatCd)
            .Select(b => TranCatBalResponse.FromEntity(b))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
