using System.Security.Claims;
using CardDemo.Contracts;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Dtos;
using CardDemo.Identity.Api.Entities;
using CardDemo.Identity.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Identity.Api.Endpoints;

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting("login");
        group.MapPost("/refresh", RefreshAsync).AllowAnonymous();
        group.MapPost("/logout", LogoutAsync).AllowAnonymous();

        group.MapGet("/me", GetCurrentUserAsync)
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        group.MapGet("/menu", GetMenuAsync)
            .RequireAuthorization(CardDemoPolicies.AuthenticatedUser);

        return group;
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        HttpContext httpContext,
        IdentityDbContext db,
        IPasswordHasher<User> passwordHasher,
        ITokenService tokenService,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
        {
            return Results.BadRequest(new { message = "Please enter User ID." });
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new { message = "Please enter Password." });
        }

        var normalizedUserId = request.UserId.Trim().ToUpperInvariant();
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.UserId == normalizedUserId, cancellationToken);

        if (user is null)
        {
            return Results.Unauthorized();
        }

        var now = timeProvider.GetUtcNow();

        if (user.IsLocked)
        {
            return AccountLockedResult();
        }

        if (user.LockoutUntil is not null && user.LockoutUntil > now)
        {
            return BackoffResult(httpContext, user.LockoutUntil.Value, now);
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            var outcome = await RecordFailedLoginWithRetryAsync(db, user, now, cancellationToken);

            if (outcome == LoginLockoutOutcome.PermanentLock)
            {
                await RevokeActiveRefreshTokensAsync(db, user.UserId, now, cancellationToken);
            }

            return outcome switch
            {
                LoginLockoutOutcome.PermanentLock => AccountLockedResult(),
                LoginLockoutOutcome.TemporaryBackoff => BackoffResult(httpContext, user.LockoutUntil!.Value, now),
                _ => Results.Unauthorized()
            };
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        LoginLockoutPolicy.Reset(user);

        var accessToken = tokenService.GenerateAccessToken(user, now);
        var refreshToken = tokenService.GenerateRefreshToken(now);

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.UserId,
            TokenHash = refreshToken.TokenHash,
            CreatedAt = now,
            ExpiresAt = refreshToken.ExpiresAt
        });

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAt,
            refreshToken.PlaintextToken,
            refreshToken.ExpiresAt,
            ToProfile(user)));
    }

    private static async Task<LoginLockoutOutcome> RecordFailedLoginWithRetryAsync(
        IdentityDbContext db,
        User user,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (user.IsLocked)
            {
                return LoginLockoutOutcome.PermanentLock;
            }

            if (user.LockoutUntil is not null && user.LockoutUntil > now)
            {
                return LoginLockoutOutcome.TemporaryBackoff;
            }

            var outcome = LoginLockoutPolicy.RecordFailedAttempt(user, now);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return outcome;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 2)
            {
                await db.Entry(user).ReloadAsync(cancellationToken);
            }
        }

        return LoginLockoutPolicy.RecordFailedAttempt(user, now);
    }

    private static async Task RevokeActiveRefreshTokensAsync(
        IdentityDbContext db,
        string userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var activeTokens = await db.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync(cancellationToken);
            if (activeTokens.Count == 0)
            {
                return;
            }

            foreach (var token in activeTokens)
            {
                token.RevokedAt = now;
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt == 0)
            {
                foreach (var token in activeTokens)
                {
                    db.Entry(token).State = EntityState.Detached;
                }
            }
        }
    }

    private static IResult AccountLockedResult() => Results.Json(
        new { message = "Account is locked due to repeated failed sign-in attempts. Contact an administrator to unlock." },
        statusCode: StatusCodes.Status423Locked);

    private static IResult BackoffResult(HttpContext httpContext, DateTimeOffset lockoutUntil, DateTimeOffset now)
    {
        var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((lockoutUntil - now).TotalSeconds));
        httpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString();
        return Results.Json(
            new
            {
                message = $"Too many failed sign-in attempts. Try again after {lockoutUntil:u}.",
                lockoutUntil,
                retryAfterSeconds
            },
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    private static async Task<IResult> RefreshAsync(
        RefreshRequest request,
        IdentityDbContext db,
        ITokenService tokenService,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Results.BadRequest(new { message = "Refresh token is required." });
        }

        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken.Trim());
        var existing = await db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        var now = timeProvider.GetUtcNow();
        if (existing is null || existing.User is null || !existing.IsActive(now))
        {
            return Results.Unauthorized();
        }

        var newAccess = tokenService.GenerateAccessToken(existing.User, now);
        var newRefresh = tokenService.GenerateRefreshToken(now);

        existing.RevokedAt = now;
        existing.ReplacedByTokenHash = newRefresh.TokenHash;

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = existing.UserId,
            TokenHash = newRefresh.TokenHash,
            CreatedAt = now,
            ExpiresAt = newRefresh.ExpiresAt
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new AuthResponse(
            newAccess.Token,
            newAccess.ExpiresAt,
            newRefresh.PlaintextToken,
            newRefresh.ExpiresAt,
            ToProfile(existing.User)));
    }

    private static async Task<IResult> LogoutAsync(
        LogoutRequest request,
        IdentityDbContext db,
        ITokenService tokenService,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var tokenHash = tokenService.HashRefreshToken(request.RefreshToken.Trim());
            var existing = await db.RefreshTokens
                .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

            if (existing is not null && existing.RevokedAt is null)
            {
                existing.RevokedAt = timeProvider.GetUtcNow();
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        return Results.NoContent();
    }

    private static async Task<IResult> GetCurrentUserAsync(
        ClaimsPrincipal principal,
        IdentityDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Results.Unauthorized();
        }

        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);

        return user is null ? Results.NotFound() : Results.Ok(ToProfile(user));
    }

    private static async Task<IResult> GetMenuAsync(
        ClaimsPrincipal principal,
        string? role,
        IMenuService menuService,
        CancellationToken cancellationToken)
    {
        var isAdmin = principal.IsInRole(CardDemoRoles.Admin);
        string targetRole;

        if (string.IsNullOrWhiteSpace(role))
        {
            targetRole = isAdmin ? CardDemoRoles.Admin : CardDemoRoles.User;
        }
        else if (string.Equals(role, CardDemoRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            if (!isAdmin)
            {
                return Results.Forbid();
            }

            targetRole = CardDemoRoles.Admin;
        }
        else
        {
            targetRole = CardDemoRoles.User;
        }

        var menu = await menuService.GetMenuForRoleAsync(targetRole, cancellationToken);
        return Results.Ok(menu);
    }

    private static UserProfileDto ToProfile(User user) => new(
        user.UserId,
        user.FirstName,
        user.LastName,
        char.ToUpperInvariant(user.UserType).ToString(),
        CardDemoRoles.FromLegacyUserType(user.UserType));
}
