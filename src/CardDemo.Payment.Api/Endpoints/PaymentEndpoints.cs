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

        group.MapGet("/", ListPaymentsAsync);
        group.MapGet("/{paymentId:guid}", GetPaymentAsync);
        group.MapPost("/", CreatePaymentAsync);

        return group;
    }

    private static async Task<IResult> ListPaymentsAsync(
        PaymentDbContext db,
        int page = 1,
        int pageSize = 20,
        long? acctId = null,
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
            .ThenByDescending(p => p.PaymentId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => PaymentResponse.FromEntity(p))
            .ToListAsync(ct);

        return Results.Ok(new PagedResponse<PaymentResponse>(items, page, pageSize, total));
    }

    private static async Task<IResult> GetPaymentAsync(
        Guid paymentId,
        PaymentDbContext db,
        CancellationToken ct)
    {
        var entity = await db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PaymentId == paymentId, ct);

        return entity is null
            ? Results.NotFound(new { error = $"Payment '{paymentId}' not found." })
            : Results.Ok(PaymentResponse.FromEntity(entity));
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
        await using var dbTransaction = isRelational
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

        // Full-balance bill payment per legacy COBIL00C.
        var amount = PaymentValidator.RoundMoney(projection.CurrBal);
        if (amount <= 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["acctId"] = ["You have nothing to pay. Account balance must be positive."]
            });
        }

        if (!string.IsNullOrWhiteSpace(projection.PendingPaymentTranId))
        {
            return Results.Conflict(new
            {
                error = $"Payment '{projection.PendingPaymentTranId.Trim()}' is still pending confirmation for account {request.AcctId}."
            });
        }

        var tranId = await db.NextTransactionIdAsync(ct);
        var paidTs = DateTimeOffset.UtcNow;

        var entity = new Entities.Payment
        {
            PaymentId = Guid.NewGuid(),
            AcctId = projection.AcctId,
            Amount = amount,
            TranId = tranId,
            PaidTs = paidTs
        };

        db.Payments.Add(entity);
        projection.CurrBal = PaymentValidator.RoundMoney(projection.CurrBal - amount);
        projection.PendingPaymentTranId = tranId;
        projection.PendingPaymentAmount = amount;
        db.EnqueueOutbox(PaymentResponse.ToBillPaidEvent(entity));

        await db.SaveChangesAsync(ct);

        if (dbTransaction is not null)
        {
            await dbTransaction.CommitAsync(ct);
        }

        var response = PaymentResponse.FromEntity(entity);
        return Results.Created($"/api/payments/{entity.PaymentId}", response);
    }
}
