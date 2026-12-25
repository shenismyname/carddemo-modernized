using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Card.Api.Data;
using CardDemo.Card.Api.Dtos;
using CardDemo.Card.Api.Entities;
using CardDemo.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Card.Api.Endpoints;

public static class CardEndpoints
{
    public static RouteGroupBuilder MapCardEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/cards")
            .WithTags("Cards")
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapGet("/", ListCardsAsync);
        group.MapGet("/{cardNum}", GetCardAsync);
        group.MapPost("/", CreateCardAsync);
        group.MapPut("/{cardNum}", UpdateCardAsync);
        group.MapDelete("/{cardNum}", DeleteCardAsync)
            .RequireAuthorization(CardDemoPolicies.AdminOnly);

        group.MapGet("/{cardNum}/xref", GetCardXrefAsync);
        group.MapPut("/{cardNum}/xref", UpsertCardXrefAsync);

        group.MapGet("/accounts/{acctId:long}/projection", GetAccountProjectionAsync);

        return group;
    }

    private static async Task<IResult> ListCardsAsync(
        CardDbContext db,
        int page = 1,
        int pageSize = 20,
        long? acctId = null,
        string? cardNum = null,
        char? status = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Entities.Card> query = db.Cards.AsNoTracking();

        if (acctId.HasValue)
        {
            if (acctId.Value <= 0 || acctId.Value > CardValidator.MaxAcctId)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["acctId"] = ["Account filter, if supplied, must be a non-zero 11 digit number."]
                });
            }

            query = query.Where(c => c.AcctId == acctId.Value);
        }

        if (!string.IsNullOrWhiteSpace(cardNum))
        {
            var normalizedCardNum = cardNum.Trim();
            if (!CardValidator.IsValidCardNum(normalizedCardNum))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["cardNum"] = ["Card ID filter, if supplied, must be a non-zero 16 digit number."]
                });
            }

            query = query.Where(c => c.CardNum == normalizedCardNum);
        }

        if (status.HasValue)
        {
            var normalizedStatus = char.ToUpperInvariant(status.Value);
            query = query.Where(c => c.ActiveStatus == normalizedStatus);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.CardNum)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => CardResponse.FromEntity(c))
            .ToListAsync(ct);

        return Results.Ok(new PagedResponse<CardResponse>(items, page, pageSize, total));
    }

    private static async Task<IResult> GetCardAsync(
        string cardNum,
        CardDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalizedCardNum = cardNum.Trim();
        if (!CardValidator.IsValidCardNum(normalizedCardNum))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["cardNum"] = ["Card number must be a non-zero 16 digit number."]
            });
        }

        var card = await cache.GetOrSetAsync(
            CacheKeys.Card(normalizedCardNum),
            async token =>
            {
                var entity = await db.Cards.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CardNum == normalizedCardNum, token);
                return entity is null ? null : CardResponse.FromEntity(entity);
            },
            cancellationToken: ct);

        return card is null
            ? Results.NotFound(new { error = $"Card {normalizedCardNum} not found." })
            : Results.Ok(card);
    }

    private static async Task<IResult> CreateCardAsync(
        CreateCardRequest request,
        CardDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var errors = CardValidator.ValidateCreate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var normalizedCardNum = request.CardNum.Trim();
        if (await db.Cards.AnyAsync(c => c.CardNum == normalizedCardNum, ct))
        {
            return Results.Conflict(new { error = $"Card {normalizedCardNum} already exists." });
        }

        var card = new Entities.Card
        {
            CardNum = normalizedCardNum,
            AcctId = request.AcctId,
            CvvCd = request.CvvCd!.Value,
            EmbossedName = request.EmbossedName.Trim(),
            ExpirationDate = request.ExpirationDate,
            ActiveStatus = char.ToUpperInvariant(request.ActiveStatus)
        };

        db.Cards.Add(card);
        db.EnqueueOutbox(CardResponse.ToUpsertedEvent(card));

        if (request.CustId.HasValue)
        {
            var xref = new CardXref
            {
                CardNum = normalizedCardNum,
                CustId = request.CustId.Value,
                AcctId = request.AcctId
            };
            db.CardXrefs.Add(xref);
            db.EnqueueOutbox(CardXrefResponse.ToUpsertedEvent(xref));
        }

        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Card(normalizedCardNum), ct);
        if (request.CustId.HasValue)
        {
            await cache.RemoveAsync(CacheKeys.Xref(normalizedCardNum), ct);
        }

        var response = CardResponse.FromEntity(card);
        return Results.Created($"/api/cards/{card.CardNum}", response);
    }

    private static async Task<IResult> UpdateCardAsync(
        string cardNum,
        UpdateCardRequest request,
        CardDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalizedCardNum = cardNum.Trim();
        if (!CardValidator.IsValidCardNum(normalizedCardNum))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["cardNum"] = ["Card number must be a non-zero 16 digit number."]
            });
        }

        var errors = CardValidator.ValidateUpdate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var card = await db.Cards.FirstOrDefaultAsync(c => c.CardNum == normalizedCardNum, ct);
        if (card is null)
        {
            return Results.NotFound(new { error = $"Card {normalizedCardNum} not found." });
        }

        card.EmbossedName = request.EmbossedName.Trim();
        card.ExpirationDate = request.ExpirationDate;
        card.ActiveStatus = char.ToUpperInvariant(request.ActiveStatus);
        if (request.CvvCd.HasValue)
        {
            card.CvvCd = request.CvvCd.Value;
        }

        db.EnqueueOutbox(CardResponse.ToUpsertedEvent(card));
        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Card(card.CardNum), ct);

        return Results.Ok(CardResponse.FromEntity(card));
    }

    private static async Task<IResult> DeleteCardAsync(
        string cardNum,
        CardDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalizedCardNum = cardNum.Trim();
        var card = await db.Cards.FirstOrDefaultAsync(c => c.CardNum == normalizedCardNum, ct);
        if (card is null)
        {
            return Results.NotFound(new { error = $"Card {normalizedCardNum} not found." });
        }

        var xref = await db.CardXrefs.FirstOrDefaultAsync(x => x.CardNum == normalizedCardNum, ct);
        if (xref is not null)
        {
            db.CardXrefs.Remove(xref);
        }

        db.Cards.Remove(card);
        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Card(normalizedCardNum), ct);
        await cache.RemoveAsync(CacheKeys.Xref(normalizedCardNum), ct);

        return Results.NoContent();
    }

    private static async Task<IResult> GetCardXrefAsync(
        string cardNum,
        CardDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalizedCardNum = cardNum.Trim();
        if (!CardValidator.IsValidCardNum(normalizedCardNum))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["cardNum"] = ["Card number must be a non-zero 16 digit number."]
            });
        }

        var xref = await cache.GetOrSetAsync(
            CacheKeys.Xref(normalizedCardNum),
            async token =>
            {
                var entity = await db.CardXrefs.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CardNum == normalizedCardNum, token);
                return entity is null ? null : CardXrefResponse.FromEntity(entity);
            },
            cancellationToken: ct);

        return xref is null
            ? Results.NotFound(new { error = $"Card xref for {normalizedCardNum} not found." })
            : Results.Ok(xref);
    }

    private static async Task<IResult> UpsertCardXrefAsync(
        string cardNum,
        UpsertCardXrefRequest request,
        CardDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var normalizedCardNum = cardNum.Trim();
        var errors = CardValidator.ValidateXref(normalizedCardNum, request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var card = await db.Cards.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CardNum == normalizedCardNum, ct);
        if (card is null)
        {
            return Results.NotFound(new { error = $"Card {normalizedCardNum} not found." });
        }

        if (card.AcctId != request.AcctId)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["acctId"] = [$"acctId ({request.AcctId}) must match the card's account ({card.AcctId})."]
            });
        }

        var xref = await db.CardXrefs.FirstOrDefaultAsync(x => x.CardNum == normalizedCardNum, ct);
        if (xref is null)
        {
            xref = new CardXref
            {
                CardNum = normalizedCardNum,
                CustId = request.CustId,
                AcctId = request.AcctId
            };
            db.CardXrefs.Add(xref);
        }
        else
        {
            xref.CustId = request.CustId;
            xref.AcctId = request.AcctId;
        }

        db.EnqueueOutbox(CardXrefResponse.ToUpsertedEvent(xref));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            if (!await db.Cards.AnyAsync(c => c.CardNum == normalizedCardNum, ct))
            {
                return Results.NotFound(new { error = $"Card {normalizedCardNum} not found." });
            }

            throw;
        }

        await cache.RemoveAsync(CacheKeys.Xref(normalizedCardNum), ct);

        return Results.Ok(CardXrefResponse.FromEntity(xref));
    }

    private static async Task<IResult> GetAccountProjectionAsync(
        long acctId,
        CardDbContext db,
        CancellationToken ct)
    {
        var projection = await db.AccountProjections.AsNoTracking()
            .FirstOrDefaultAsync(p => p.AcctId == acctId, ct);

        return projection is null
            ? Results.NotFound(new { error = $"Account projection {acctId} not found." })
            : Results.Ok(AccountProjectionResponse.FromEntity(projection));
    }
}
