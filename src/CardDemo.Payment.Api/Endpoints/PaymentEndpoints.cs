using System.Data;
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
        // RepeatableRead ensures account_projection and payments reads share a single MVCC snapshot,
        // preventing a race where AccountUpsertedConsumer confirms a payment and zeroes curr_bal between reads.
        await using var dbTransaction = isRelational
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;

        var projection = await db.AccountProjections.AsNoTracking()
            .FirstOrDefaultAsync(p => p.AcctId == request.AcctId, ct);

        if (projection is null)
        {
            return Results.NotFound(new { error = $"Account {request.AcctId} not found." });
        }

        var pendingPayment = await db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.AcctId == request.AcctId && p.Status == Entities.PaymentStatus.Pending,
                ct);
        if (pendingPayment is not null)
        {
            return Results.Conflict(new
            {
                error = $"Payment '{pendingPayment.TranId.Trim()}' is still pending confirmation for account {request.AcctId}."
            });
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

        var tranId = await db.NextTransactionIdAsync(ct);
        var paidTs = DateTimeOffset.UtcNow;

        var entity = new Entities.Payment
        {
            PaymentId = Guid.NewGuid(),
            AcctId = projection.AcctId,
            Amount = amount,
            TranId = tranId,
            Status = Entities.PaymentStatus.Pending,
            PaidTs = paidTs
        };

        db.Payments.Add(entity);
        db.EnqueueOutbox(PaymentResponse.ToBillPaidEvent(entity));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_payments_acct_id_pending" })
        {
            return Results.Conflict(new
            {
                error = $"A payment is already pending confirmation for account {request.AcctId}."
            });
        }

        if (dbTransaction is not null)
        {
            await dbTransaction.CommitAsync(ct);
        }

        var response = PaymentResponse.FromEntity(entity);
        return Results.Created($"/api/payments/{entity.PaymentId}", response);
    }
}
