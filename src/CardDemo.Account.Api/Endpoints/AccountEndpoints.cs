using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Account.Api.Endpoints;

public static class AccountEndpoints
{
    public static RouteGroupBuilder MapAccountEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/accounts")
            .WithTags("Accounts")
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapGet("/", ListAccountsAsync);
        group.MapGet("/{id:long}", GetAccountAsync);
        group.MapPost("/", CreateAccountAsync);
        group.MapPut("/{id:long}", UpdateAccountAsync);
        group.MapDelete("/{id:long}", DeleteAccountAsync)
            .RequireAuthorization(CardDemoPolicies.AdminOnly);

        return group;
    }

    private static async Task<IResult> ListAccountsAsync(
        AccountDbContext db,
        int page = 1,
        int pageSize = 20,
        char? status = null,
        string? groupId = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Entities.Account> query = db.Accounts.AsNoTracking();
        if (status.HasValue)
        {
            var normalizedStatus = char.ToUpperInvariant(status.Value);
            query = query.Where(a => a.ActiveStatus == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(groupId))
        {
            var normalizedGroup = groupId.Trim();
            query = query.Where(a => a.GroupId == normalizedGroup);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(a => a.AcctId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => AccountResponse.FromEntity(a))
            .ToListAsync(ct);

        return Results.Ok(new PagedResponse<AccountResponse>(items, page, pageSize, total));
    }

    private static async Task<IResult> GetAccountAsync(
        long id,
        AccountDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var account = await cache.GetOrSetAsync(
            CacheKeys.Account(id),
            async token =>
            {
                var entity = await db.Accounts.AsNoTracking()
                    .FirstOrDefaultAsync(a => a.AcctId == id, token);
                return entity is null ? null : AccountResponse.FromEntity(entity);
            },
            cancellationToken: ct);

        return account is null
            ? Results.NotFound(new { error = $"Account {id} not found." })
            : Results.Ok(account);
    }

    private static async Task<IResult> CreateAccountAsync(
        CreateAccountRequest request,
        AccountDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var errors = AccountValidator.Validate(
            request.AcctId,
            request.ActiveStatus,
            request.CreditLimit,
            request.CashCreditLimit,
            request.AddrZip,
            request.GroupId);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        long acctId;
        if (request.AcctId.HasValue)
        {
            acctId = request.AcctId.Value;
            if (await db.Accounts.AnyAsync(a => a.AcctId == acctId, ct))
            {
                return Results.Conflict(new { error = $"Account {acctId} already exists." });
            }
        }
        else
        {
            var maxId = await db.Accounts.Select(a => (long?)a.AcctId).MaxAsync(ct) ?? 0L;
            acctId = maxId + 1;
        }

        var account = new Entities.Account
        {
            AcctId = acctId,
            ActiveStatus = char.ToUpperInvariant(request.ActiveStatus),
            CurrBal = AccountValidator.RoundMoney(request.CurrBal),
            CreditLimit = AccountValidator.RoundMoney(request.CreditLimit),
            CashCreditLimit = AccountValidator.RoundMoney(request.CashCreditLimit),
            OpenDate = request.OpenDate,
            ExpirationDate = request.ExpirationDate,
            ReissueDate = request.ReissueDate,
            CurrCycCredit = AccountValidator.RoundMoney(request.CurrCycCredit),
            CurrCycDebit = AccountValidator.RoundMoney(request.CurrCycDebit),
            AddrZip = NormalizeOptional(request.AddrZip),
            GroupId = NormalizeOptional(request.GroupId)
        };

        db.Accounts.Add(account);
        db.EnqueueOutbox(AccountResponse.ToUpsertedEvent(account));
        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Account(account.AcctId), ct);

        var response = AccountResponse.FromEntity(account);
        return Results.Created($"/api/accounts/{account.AcctId}", response);
    }

    private static async Task<IResult> UpdateAccountAsync(
        long id,
        UpdateAccountRequest request,
        AccountDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var errors = AccountValidator.Validate(
            acctId: null,
            request.ActiveStatus,
            request.CreditLimit,
            request.CashCreditLimit,
            request.AddrZip,
            request.GroupId);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var account = await db.Accounts.FirstOrDefaultAsync(a => a.AcctId == id, ct);
        if (account is null)
        {
            return Results.NotFound(new { error = $"Account {id} not found." });
        }

        account.ActiveStatus = char.ToUpperInvariant(request.ActiveStatus);
        account.CurrBal = AccountValidator.RoundMoney(request.CurrBal);
        account.CreditLimit = AccountValidator.RoundMoney(request.CreditLimit);
        account.CashCreditLimit = AccountValidator.RoundMoney(request.CashCreditLimit);
        account.OpenDate = request.OpenDate;
        account.ExpirationDate = request.ExpirationDate;
        account.ReissueDate = request.ReissueDate;
        account.CurrCycCredit = AccountValidator.RoundMoney(request.CurrCycCredit);
        account.CurrCycDebit = AccountValidator.RoundMoney(request.CurrCycDebit);
        account.AddrZip = NormalizeOptional(request.AddrZip);
        account.GroupId = NormalizeOptional(request.GroupId);

        db.EnqueueOutbox(AccountResponse.ToUpsertedEvent(account));
        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Account(account.AcctId), ct);

        return Results.Ok(AccountResponse.FromEntity(account));
    }

    private static async Task<IResult> DeleteAccountAsync(
        long id,
        AccountDbContext db,
        ICacheService cache,
        CancellationToken ct)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(a => a.AcctId == id, ct);
        if (account is null)
        {
            return Results.NotFound(new { error = $"Account {id} not found." });
        }

        db.Accounts.Remove(account);
        await db.SaveChangesAsync(ct);

        await cache.RemoveAsync(CacheKeys.Account(id), ct);

        return Results.NoContent();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
