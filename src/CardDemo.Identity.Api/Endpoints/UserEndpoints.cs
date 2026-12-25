using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Dtos;
using CardDemo.Identity.Api.Entities;
using CardDemo.Identity.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Identity.Api.Endpoints;

public static class UserEndpoints
{
    private const int DefaultPageSize = 10;
    private const int MaxPageSize = 100;

    public static RouteGroupBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users")
            .RequireAuthorization(CardDemoPolicies.AdminOnly);

        group.MapGet("/", ListUsersAsync);
        group.MapGet("/{userId}", GetUserByIdAsync);
        group.MapPost("/", CreateUserAsync);
        group.MapPut("/{userId}", UpdateUserAsync);
        group.MapPost("/{userId}/unlock", UnlockUserAsync);
        group.MapDelete("/{userId}", DeleteUserAsync);

        return group;
    }

    private static async Task<IResult> ListUsersAsync(
        IdentityDbContext db,
        int page = 1,
        int pageSize = DefaultPageSize,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(u =>
                u.UserId.ToUpper().Contains(term) ||
                u.FirstName.ToUpper().Contains(term) ||
                u.LastName.ToUpper().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(u => u.UserId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new UserDto(
                u.UserId,
                u.FirstName,
                u.LastName,
                u.UserType.ToString(),
                CardDemoRoles.FromLegacyUserType(u.UserType),
                u.IsLocked,
                u.LockoutUntil))
            .ToListAsync(cancellationToken);

        return Results.Ok(new PagedUsersResponse(
            items,
            page,
            pageSize,
            totalCount,
            HasPreviousPage: page > 1,
            HasNextPage: page * pageSize < totalCount));
    }

    private static async Task<IResult> GetUserByIdAsync(
        string userId,
        IdentityDbContext db,
        CancellationToken cancellationToken)
    {
        var normalized = userId.Trim().ToUpperInvariant();
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == normalized, cancellationToken);

        return user is null ? Results.NotFound(new { message = "User ID not found." }) : Results.Ok(ToDto(user));
    }

    private static async Task<IResult> CreateUserAsync(
        CreateUserRequest request,
        IdentityDbContext db,
        IPasswordHasher<User> passwordHasher,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateCreateRequest(request, out var userId, out var firstName, out var lastName, out var userType);
        if (validationError is not null)
        {
            return Results.BadRequest(new { message = validationError });
        }

        var exists = await db.Users.AnyAsync(u => u.UserId == userId, cancellationToken);
        if (exists)
        {
            return Results.Conflict(new { message = $"User ID '{userId}' already exists." });
        }

        var user = new User
        {
            UserId = userId,
            FirstName = firstName,
            LastName = lastName,
            UserType = userType
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        db.EnqueueOutbox(new IdentityUserCreated(user.UserId, user.FirstName, user.LastName, user.UserType));

        await db.SaveChangesAsync(cancellationToken);

        return Results.Created($"/api/users/{user.UserId}", ToDto(user));
    }

    private static async Task<IResult> UpdateUserAsync(
        string userId,
        UpdateUserRequest request,
        IdentityDbContext db,
        IPasswordHasher<User> passwordHasher,
        ITokenRevocationStore tokenRevocationStore,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateUpdateRequest(request, out var firstName, out var lastName, out var userType);
        if (validationError is not null)
        {
            return Results.BadRequest(new { message = validationError });
        }

        var normalized = userId.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == normalized, cancellationToken);
        if (user is null)
        {
            return Results.NotFound(new { message = "User ID not found." });
        }

        var isCurrentlyAdmin = char.ToUpperInvariant(user.UserType) == 'A';
        if (isCurrentlyAdmin && userType != 'A')
        {
            var adminCount = await db.Users.CountAsync(u => u.UserType == 'A', cancellationToken);
            if (adminCount <= 1)
            {
                return Results.BadRequest(new { message = "Cannot demote the last remaining administrator." });
            }
        }

        var roleChanged = char.ToUpperInvariant(user.UserType) != userType;
        var passwordChanged = !string.IsNullOrWhiteSpace(request.Password);

        user.FirstName = firstName;
        user.LastName = lastName;
        user.UserType = userType;

        if (passwordChanged)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password!);
            LoginLockoutPolicy.Reset(user);
        }

        DateTimeOffset? revokedAt = null;
        if (passwordChanged || roleChanged)
        {
            var now = timeProvider.GetUtcNow();
            revokedAt = now;
            var activeTokens = await db.RefreshTokens
                .Where(t => t.UserId == normalized && t.RevokedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var token in activeTokens)
            {
                token.RevokedAt = now;
            }
        }

        db.EnqueueOutbox(new IdentityUserUpdated(user.UserId, user.FirstName, user.LastName, user.UserType));

        await db.SaveChangesAsync(cancellationToken);

        if (revokedAt is not null)
        {
            await tokenRevocationStore.RevokeUserTokensAsync(user.UserId, revokedAt.Value, cancellationToken);
        }

        return Results.Ok(ToDto(user));
    }

    private static async Task<IResult> UnlockUserAsync(
        string userId,
        IdentityDbContext db,
        CancellationToken cancellationToken)
    {
        var normalized = userId.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == normalized, cancellationToken);
        if (user is null)
        {
            return Results.NotFound(new { message = "User ID not found." });
        }

        LoginLockoutPolicy.Reset(user);
        await db.SaveChangesAsync(cancellationToken);

        return Results.NoContent();
    }

    private static async Task<IResult> DeleteUserAsync(
        string userId,
        IdentityDbContext db,
        ITokenRevocationStore tokenRevocationStore,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var normalized = userId.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == normalized, cancellationToken);
        if (user is null)
        {
            return Results.NotFound(new { message = "User ID not found." });
        }

        if (char.ToUpperInvariant(user.UserType) == 'A')
        {
            var adminCount = await db.Users.CountAsync(u => u.UserType == 'A', cancellationToken);
            if (adminCount <= 1)
            {
                return Results.BadRequest(new { message = "Cannot delete the last remaining administrator." });
            }
        }

        var tokens = await db.RefreshTokens
            .Where(t => t.UserId == normalized)
            .ToListAsync(cancellationToken);

        if (tokens.Count > 0)
        {
            db.RefreshTokens.RemoveRange(tokens);
        }

        db.Users.Remove(user);
        db.EnqueueOutbox(new IdentityUserDeleted(user.UserId));

        await db.SaveChangesAsync(cancellationToken);
        await tokenRevocationStore.RevokeUserTokensAsync(user.UserId, timeProvider.GetUtcNow(), cancellationToken);

        return Results.NoContent();
    }

    private static string? ValidateCreateRequest(
        CreateUserRequest request,
        out string userId,
        out string firstName,
        out string lastName,
        out char userType)
    {
        userId = request.UserId?.Trim().ToUpperInvariant() ?? string.Empty;
        firstName = request.FirstName?.Trim() ?? string.Empty;
        lastName = request.LastName?.Trim() ?? string.Empty;
        userType = 'U';

        if (string.IsNullOrEmpty(userId))
        {
            return "User ID can not be empty.";
        }

        if (userId.Length > 8)
        {
            return "User ID must be at most 8 characters.";
        }

        if (!userId.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
        {
            return "User ID may contain only letters, digits, underscores, and hyphens.";
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return "Password can not be empty.";
        }

        if (request.Password.Length > 64)
        {
            return "Password must be at most 64 characters.";
        }

        return ValidateCommonFields(firstName, lastName, request.UserType, out userType);
    }

    private static string? ValidateUpdateRequest(
        UpdateUserRequest request,
        out string firstName,
        out string lastName,
        out char userType)
    {
        firstName = request.FirstName?.Trim() ?? string.Empty;
        lastName = request.LastName?.Trim() ?? string.Empty;
        userType = 'U';

        if (request.Password is not null && request.Password.Length > 64)
        {
            return "Password must be at most 64 characters.";
        }

        return ValidateCommonFields(firstName, lastName, request.UserType, out userType);
    }

    private static string? ValidateCommonFields(
        string firstName,
        string lastName,
        string? rawUserType,
        out char userType)
    {
        userType = 'U';

        if (string.IsNullOrEmpty(firstName))
        {
            return "First Name can not be empty.";
        }

        if (firstName.Length > 20)
        {
            return "First Name must be at most 20 characters.";
        }

        if (string.IsNullOrEmpty(lastName))
        {
            return "Last Name can not be empty.";
        }

        if (lastName.Length > 20)
        {
            return "Last Name must be at most 20 characters.";
        }

        if (string.IsNullOrWhiteSpace(rawUserType) || rawUserType.Trim().Length != 1)
        {
            return "User Type must be 'A' (Admin) or 'U' (User).";
        }

        var normalizedType = char.ToUpperInvariant(rawUserType.Trim()[0]);
        if (normalizedType is not ('A' or 'U'))
        {
            return "User Type must be 'A' (Admin) or 'U' (User).";
        }

        userType = normalizedType;
        return null;
    }

    private static UserDto ToDto(User user) => new(
        user.UserId,
        user.FirstName,
        user.LastName,
        char.ToUpperInvariant(user.UserType).ToString(),
        CardDemoRoles.FromLegacyUserType(user.UserType),
        user.IsLocked,
        user.LockoutUntil);
}
