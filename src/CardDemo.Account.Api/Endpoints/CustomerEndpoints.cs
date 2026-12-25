using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.Account.Api.Entities;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Account.Api.Endpoints;

public static class CustomerEndpoints
{
    public static RouteGroupBuilder MapCustomerEndpoints(this IEndpointRouteBuilder routes, bool requireAuth)
    {
        var group = routes.MapGroup("/api/customers").WithTags("Customers");
        if (requireAuth)
        {
            group.RequireAuthorization(CardDemoPolicies.AuthenticatedUser);
        }

        group.MapGet("/", ListCustomersAsync);
        group.MapGet("/{id:long}", GetCustomerAsync);
        group.MapPost("/", CreateCustomerAsync);
        group.MapPut("/{id:long}", UpdateCustomerAsync);

        var deleteEndpoint = group.MapDelete("/{id:long}", DeleteCustomerAsync);
        if (requireAuth)
        {
            deleteEndpoint.RequireAuthorization(CardDemoPolicies.AdminOnly);
        }

        return group;
    }

    private static async Task<IResult> ListCustomersAsync(
        AccountDbContext db,
        int page = 1,
        int pageSize = 20,
        string? lastName = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        IQueryable<Customer> query = db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(lastName))
        {
            var filter = lastName.Trim().ToUpperInvariant();
            query = query.Where(c => c.LastName.ToUpper().Contains(filter));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.CustId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => CustomerResponse.FromEntity(c))
            .ToListAsync(ct);

        return Results.Ok(new PagedResponse<CustomerResponse>(items, page, pageSize, total));
    }

    private static async Task<IResult> GetCustomerAsync(
        long id,
        AccountDbContext db,
        CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.CustId == id, ct);

        return customer is null
            ? Results.NotFound(new { error = $"Customer {id} not found." })
            : Results.Ok(CustomerResponse.FromEntity(customer));
    }

    private static async Task<IResult> CreateCustomerAsync(
        CreateCustomerRequest request,
        AccountDbContext db,
        CancellationToken ct)
    {
        var errors = CustomerValidator.Validate(
            request.CustId,
            request.FirstName,
            request.MiddleName,
            request.LastName,
            request.AddrLine1,
            request.AddrLine2,
            request.AddrLine3,
            request.StateCd,
            request.CountryCd,
            request.Zip,
            request.Phone1,
            request.Phone2,
            request.Ssn,
            request.GovtId,
            request.EftAccountId,
            request.PriCardHolderInd,
            request.FicoScore);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        long custId;
        if (request.CustId.HasValue)
        {
            custId = request.CustId.Value;
            if (await db.Customers.AnyAsync(c => c.CustId == custId, ct))
            {
                return Results.Conflict(new { error = $"Customer {custId} already exists." });
            }
        }
        else
        {
            var maxId = await db.Customers.Select(c => (long?)c.CustId).MaxAsync(ct) ?? 0L;
            custId = maxId + 1;
        }

        var customer = new Customer
        {
            CustId = custId,
            FirstName = request.FirstName.Trim(),
            MiddleName = NormalizeOptional(request.MiddleName),
            LastName = request.LastName.Trim(),
            AddrLine1 = NormalizeOptional(request.AddrLine1),
            AddrLine2 = NormalizeOptional(request.AddrLine2),
            AddrLine3 = NormalizeOptional(request.AddrLine3),
            StateCd = NormalizeOptional(request.StateCd)?.ToUpperInvariant(),
            CountryCd = NormalizeOptional(request.CountryCd)?.ToUpperInvariant(),
            Zip = NormalizeOptional(request.Zip),
            Phone1 = NormalizeOptional(request.Phone1),
            Phone2 = NormalizeOptional(request.Phone2),
            Ssn = SsnMasker.Normalize(request.Ssn),
            GovtId = NormalizeOptional(request.GovtId),
            Dob = request.Dob,
            EftAccountId = NormalizeOptional(request.EftAccountId),
            PriCardHolderInd = request.PriCardHolderInd.HasValue
                ? char.ToUpperInvariant(request.PriCardHolderInd.Value)
                : null,
            FicoScore = request.FicoScore
        };

        db.Customers.Add(customer);
        db.EnqueueOutbox(CustomerResponse.ToUpsertedEvent(customer));
        await db.SaveChangesAsync(ct);

        var response = CustomerResponse.FromEntity(customer);
        return Results.Created($"/api/customers/{customer.CustId}", response);
    }

    private static async Task<IResult> UpdateCustomerAsync(
        long id,
        UpdateCustomerRequest request,
        AccountDbContext db,
        CancellationToken ct)
    {
        var errors = CustomerValidator.Validate(
            custId: null,
            request.FirstName,
            request.MiddleName,
            request.LastName,
            request.AddrLine1,
            request.AddrLine2,
            request.AddrLine3,
            request.StateCd,
            request.CountryCd,
            request.Zip,
            request.Phone1,
            request.Phone2,
            request.Ssn,
            request.GovtId,
            request.EftAccountId,
            request.PriCardHolderInd,
            request.FicoScore);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustId == id, ct);
        if (customer is null)
        {
            return Results.NotFound(new { error = $"Customer {id} not found." });
        }

        customer.FirstName = request.FirstName.Trim();
        customer.MiddleName = NormalizeOptional(request.MiddleName);
        customer.LastName = request.LastName.Trim();
        customer.AddrLine1 = NormalizeOptional(request.AddrLine1);
        customer.AddrLine2 = NormalizeOptional(request.AddrLine2);
        customer.AddrLine3 = NormalizeOptional(request.AddrLine3);
        customer.StateCd = NormalizeOptional(request.StateCd)?.ToUpperInvariant();
        customer.CountryCd = NormalizeOptional(request.CountryCd)?.ToUpperInvariant();
        customer.Zip = NormalizeOptional(request.Zip);
        customer.Phone1 = NormalizeOptional(request.Phone1);
        customer.Phone2 = NormalizeOptional(request.Phone2);
        var normalizedSsn = SsnMasker.Normalize(request.Ssn);
        if (normalizedSsn is not null)
        {
            customer.Ssn = normalizedSsn;
        }
        customer.GovtId = NormalizeOptional(request.GovtId);
        customer.Dob = request.Dob;
        customer.EftAccountId = NormalizeOptional(request.EftAccountId);
        customer.PriCardHolderInd = request.PriCardHolderInd.HasValue
            ? char.ToUpperInvariant(request.PriCardHolderInd.Value)
            : null;
        customer.FicoScore = request.FicoScore;

        db.EnqueueOutbox(CustomerResponse.ToUpsertedEvent(customer));
        await db.SaveChangesAsync(ct);

        return Results.Ok(CustomerResponse.FromEntity(customer));
    }

    private static async Task<IResult> DeleteCustomerAsync(
        long id,
        AccountDbContext db,
        CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustId == id, ct);
        if (customer is null)
        {
            return Results.NotFound(new { error = $"Customer {id} not found." });
        }

        db.Customers.Remove(customer);
        await db.SaveChangesAsync(ct);

        return Results.NoContent();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
