using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using CardDemo.Payment.Api.Data;
using CardDemo.Payment.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Payment.Api.Endpoints;

public static class PaymentEndpoints
{
    public static RouteGroupBuilder MapPaymentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/payments")
            .WithTags("Payments")
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapPost("/", CreatePaymentAsync);
        group.MapGet("/", ListPaymentsAsync);
        group.MapGet("/account/{acctId:long}", GetPaymentsByAccountAsync);
        group.MapGet("/accounts/{acctId:long}/balance", GetAccountBalanceAsync);
        group.MapGet("/{paymentId:guid}", GetPaymentAsync);

        return group;
    }

    private static async Task<IResult> CreatePaymentAsync(
        CreatePaymentRequest request,
        PaymentDbContext db,
        CancellationToken ct)
    {
        var errors = PaymentValidator.ValidateCreate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var isRelational = db.Database.IsRelational();
        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        var projection = isRelational
            ? await db.AccountProjections
                .FromSqlInterpolated($"SELECT * FROM account_projection WHERE acct_id = {request.AcctId} FOR UPDATE")
                .FirstOrDefaultAsync(ct)
            : await db.AccountProjections.FirstOrDefaultAsync(p => p.AcctId == request.AcctId, ct);

        if (projection is null)
        {
            return Results.NotFound(new { error = $"Account {request.AcctId} not found." });
        }

        // Matches legacy COBIL00C: pay full current balance; reject when balance <= 0.
        var amount = PaymentValidator.RoundMoney(projection.CurrBal);
        if (amount <= 0m)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["acctId"] = ["You have nothing to pay. Account current balance must be greater than zero."]
            });
        }

        var paidTs = DateTimeOffset.UtcNow;
        var tranId = await db.NextTransactionIdAsync(ct);

        var payment = new Entities.Payment
        {
            PaymentId = Guid.NewGuid(),
            AcctId = projection.AcctId,
            Amount = amount,
            TranId = tranId,
            PaidTs = paidTs
        };

        db.Payments.Add(payment);
        projection.CurrBal = PaymentValidator.RoundMoney(projection.CurrBal - amount);

        db.EnqueueOutbox(PaymentResponse.ToBillPaidEvent(payment));
        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        return Results.Created($"/api/payments/{payment.PaymentId}", PaymentResponse.FromEntity(payment));
    }

    private static async Task<IResult> ListPaymentsAsync(
        PaymentDbContext db,
        long? acctId = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Entities.Payment> query = db.Payments.AsNoTracking();

        if (acctId.HasValue)
        {
            query = query.Where(p => p.AcctId == acctId.Value);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PaidTs)
            .ThenBy(p => p.PaymentId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => PaymentResponse.FromEntity(p))
            .ToListAsync(ct);

        return Results.Ok(new PagedResponse<PaymentResponse>(items, page, pageSize, total));
    }

    private static Task<IResult> GetPaymentsByAccountAsync(
        long acctId,
        PaymentDbContext db,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default) =>
        ListPaymentsAsync(db, acctId, page, pageSize, ct);

    private static async Task<IResult> GetPaymentAsync(
        Guid paymentId,
        PaymentDbContext db,
        CancellationToken ct)
    {
        var payment = await db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PaymentId == paymentId, ct);

        return payment is null
            ? Results.NotFound(new { error = $"Payment '{paymentId}' not found." })
            : Results.Ok(PaymentResponse.FromEntity(payment));
    }

    private static async Task<IResult> GetAccountBalanceAsync(
        long acctId,
        PaymentDbContext db,
        CancellationToken ct)
    {
        var projection = await db.AccountProjections.AsNoTracking()
            .FirstOrDefaultAsync(p => p.AcctId == acctId, ct);

        return projection is null
            ? Results.NotFound(new { error = $"Account {acctId} not found." })
            : Results.Ok(AccountBalanceResponse.FromEntity(projection));
    }
}
