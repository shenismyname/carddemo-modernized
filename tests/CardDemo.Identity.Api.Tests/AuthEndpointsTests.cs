using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.Contracts;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Dtos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Identity.Api.Tests;

public sealed class AuthEndpointsTests
{
    [Fact]
    public async Task Login_WithValidAdminCredentials_ReturnsJwtRefreshTokenAndAdminMenu()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var testCredential = $"Admin-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("ADMIN001", "Alice", "Admin", testCredential, 'A');

        using var client = factory.CreateClient();

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin001", testCredential));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));
        Assert.Equal("ADMIN001", auth.User.UserId);
        Assert.Equal("A", auth.User.UserType);
        Assert.Equal(CardDemoRoles.Admin, auth.User.Role);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var meResp = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
        var profile = await meResp.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.NotNull(profile);
        Assert.Equal("ADMIN001", profile.UserId);

        var menuResp = await client.GetAsync("/api/auth/menu");
        Assert.Equal(HttpStatusCode.OK, menuResp.StatusCode);
        var menu = await menuResp.Content.ReadFromJsonAsync<MenuResponse>();
        Assert.NotNull(menu);
        Assert.Equal(CardDemoRoles.Admin, menu.Role);
        Assert.Equal("COADM01", menu.LegacyScreen);
        Assert.NotEmpty(menu.Items);

        // Verify menu was cached under CacheKeys.Menu(Admin)
        using var scope = factory.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
        var cachedMenu = await cache.GetAsync<MenuResponse>(CacheKeys.Menu(CardDemoRoles.Admin));
        Assert.NotNull(cachedMenu);
        Assert.Equal("COADM01", cachedMenu.LegacyScreen);
    }

    [Fact]
    public async Task Login_WithRegularUser_GetsUserMenuAndCannotRequestAdminMenu()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var testCredential = $"User-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("USER0001", "Bob", "Regular", testCredential, 'U');

        using var client = factory.CreateClient();

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("USER0001", testCredential));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.Equal(CardDemoRoles.User, auth.User.Role);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var menuResp = await client.GetAsync("/api/auth/menu");
        Assert.Equal(HttpStatusCode.OK, menuResp.StatusCode);
        var menu = await menuResp.Content.ReadFromJsonAsync<MenuResponse>();
        Assert.NotNull(menu);
        Assert.Equal(CardDemoRoles.User, menu.Role);
        Assert.Equal("COMEN01", menu.LegacyScreen);
        Assert.Equal(10, menu.Items.Count);

        var forbiddenMenu = await client.GetAsync("/api/auth/menu?role=Admin");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenMenu.StatusCode);
    }

    [Fact]
    public async Task Login_WithInvalidCredentialsOrMissingFields_FailsAppropriately()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var testCredential = $"Pass-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("USER0002", "Jane", "Doe", testCredential, 'U');

        using var client = factory.CreateClient();

        var emptyUserResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("", testCredential));
        Assert.Equal(HttpStatusCode.BadRequest, emptyUserResp.StatusCode);

        var wrongPassResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("USER0002", "wrong-value"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassResp.StatusCode);

        var unknownUserResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("NOEXIST1", testCredential));
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUserResp.StatusCode);
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndLogoutRevokesIt()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var testCredential = $"Pass-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("USER0003", "Sam", "Smith", testCredential, 'U');

        using var client = factory.CreateClient();

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("USER0003", testCredential));
        var initial = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(initial);

        var refreshResp = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(initial.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
        var rotated = await refreshResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(rotated);
        Assert.NotEqual(initial.RefreshToken, rotated.RefreshToken);

        // Old refresh token is now revoked and must be rejected.
        var replayResp = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(initial.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, replayResp.StatusCode);

        // Logout revokes the active refresh token.
        var logoutResp = await client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);

        var afterLogoutResp = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogoutResp.StatusCode);
    }

    [Fact]
    public async Task Initializer_BootstrapsFirstAdmin_WhenConfigured()
    {
        var bootstrapPass = $"Boot-{Guid.NewGuid():N}";
        await using var factory = new IdentityWebApplicationFactory(new Dictionary<string, string?>
        {
            ["Identity:BootstrapAdmin:UserId"] = "BOOTADM1",
            ["Identity:BootstrapAdmin:Password"] = bootstrapPass
        });

        using var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("BOOTADM1", bootstrapPass));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.Equal(CardDemoRoles.Admin, auth.User.Role);
    }

    [Theory]
    [InlineData("TOOLONGID")]
    [InlineData("OPS.ADM")]
    [InlineData("BAD/ADM")]
    public async Task Initializer_RejectsInvalidBootstrapAdminUserId(string invalidUserId)
    {
        var bootstrapPass = $"Boot-{Guid.NewGuid():N}";
        await using var factory = new IdentityWebApplicationFactory(new Dictionary<string, string?>
        {
            ["Identity:BootstrapAdmin:UserId"] = invalidUserId,
            ["Identity:BootstrapAdmin:Password"] = bootstrapPass
        });

        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    [Fact]
    public async Task Initializer_SkipsBootstrapAdmin_WhenAdminAlreadyExists()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var existingPass = $"Exist-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("EXISTADM", "Existing", "Admin", existingPass, 'A');

        var bootstrapConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Identity:BootstrapAdmin:UserId"] = "BOOTADM2",
                ["Identity:BootstrapAdmin:Password"] = $"Boot-{Guid.NewGuid():N}"
            })
            .Build();

        await IdentityDbInitializer.InitializeAsync(factory.Services, bootstrapConfig);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.NotNull(await db.Users.FindAsync("EXISTADM"));
        Assert.Null(await db.Users.FindAsync("BOOTADM2"));
    }

    [Fact]
    public async Task Login_AfterThreeFailedAttempts_EnforcesProgressiveBackoff_ThenLocksUntilAdminUnlocks()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow.AddHours(-34).AddMinutes(-2));
        await using var factory = new IdentityWebApplicationFactory(timeProvider: clock);

        var adminPass = $"Admin-{Guid.NewGuid():N}";
        var userPass = $"User-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("ADMIN001", "Alice", "Admin", adminPass, 'A');
        await factory.SeedUserAsync("LOCKUSR1", "Locked", "Target", userPass, 'U');

        using var client = factory.CreateClient();

        // Seed an active refresh token for the user so we can verify permanent lock revokes it.
        var initialLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", userPass));
        Assert.Equal(HttpStatusCode.OK, initialLogin.StatusCode);
        var initialAuth = await initialLogin.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(initialAuth);

        // Attempts 1, 2, 3 fail with 401 Unauthorized (no backoff yet).
        for (var i = 0; i < 3; i++)
        {
            var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", "wrong"));
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        // Attempt 4 (> 3 times) triggers Stage 1: 1-hour backoff (429 Too Many Requests).
        var stage1 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", "wrong"));
        Assert.Equal(HttpStatusCode.TooManyRequests, stage1.StatusCode);
        Assert.Equal("3600", stage1.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());

        // Even with the right password during the 1-hour backoff window, sign-in is rejected.
        clock.Advance(TimeSpan.FromMinutes(30));
        var duringBackoff = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", userPass));
        Assert.Equal(HttpStatusCode.TooManyRequests, duringBackoff.StatusCode);

        // After 1-hour backoff expires, another failure triggers Stage 2: 3-hour backoff.
        clock.Advance(TimeSpan.FromMinutes(31));
        var stage2 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", "wrong"));
        Assert.Equal(HttpStatusCode.TooManyRequests, stage2.StatusCode);
        Assert.Equal("10800", stage2.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());

        // After 3-hour backoff expires, another failure triggers Stage 3: 6-hour backoff.
        clock.Advance(TimeSpan.FromHours(3) + TimeSpan.FromSeconds(1));
        var stage3 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", "wrong"));
        Assert.Equal(HttpStatusCode.TooManyRequests, stage3.StatusCode);
        Assert.Equal("21600", stage3.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());

        // After 6-hour backoff expires, another failure permanently locks the account (423 Locked).
        clock.Advance(TimeSpan.FromHours(6) + TimeSpan.FromSeconds(1));
        var locked = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", "wrong"));
        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);

        // Active refresh tokens and existing access tokens are revoked immediately when permanently locked.
        var refreshResp = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(initialAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResp.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", initialAuth.AccessToken);
        var revokedMeResp = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, revokedMeResp.StatusCode);
        client.DefaultRequestHeaders.Authorization = null;

        // Remains locked even after 24 hours with the correct password.
        clock.Advance(TimeSpan.FromHours(24));
        var stillLocked = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", userPass));
        Assert.Equal(HttpStatusCode.Locked, stillLocked.StatusCode);

        // Admin unlocks the account -> user can sign in again.
        var adminLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", adminPass));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(adminAuth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        var unlockResp = await client.PostAsync("/api/users/LOCKUSR1/unlock", null);
        Assert.Equal(HttpStatusCode.NoContent, unlockResp.StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        var recoveredLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("LOCKUSR1", userPass));
        Assert.Equal(HttpStatusCode.OK, recoveredLogin.StatusCode);
    }

    [Fact]
    public async Task Login_PerIpRateLimiter_Returns429WhenPermitLimitExceeded()
    {
        await using var factory = new IdentityWebApplicationFactory(new Dictionary<string, string?>
        {
            ["Identity:LoginRateLimit:PermitLimit"] = "2",
            ["Identity:LoginRateLimit:WindowSeconds"] = "60"
        });

        using var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("NOEXIST1", "wrong"));
        var second = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("NOEXIST2", "wrong"));
        var third = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("NOEXIST3", "wrong"));

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Fact]
    public async Task Login_SoleRemainingUnlockedAdmin_IsCappedAtMaxTemporaryBackoffInsteadOfPermanentLock()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow.AddHours(-34).AddMinutes(-2));
        await using var factory = new IdentityWebApplicationFactory(timeProvider: clock);

        var admin1Pass = $"Admin1-{Guid.NewGuid():N}";
        var admin2Pass = $"Admin2-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("ADMIN001", "Alice", "Admin", admin1Pass, 'A');
        await factory.SeedUserAsync("ADMIN002", "Bob", "Admin", admin2Pass, 'A');

        using var client = factory.CreateClient();

        // With 2 unlocked admins, ADMIN001 can still progress all the way to permanent lock (423).
        for (var i = 0; i < 3; i++)
        {
            var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", "wrong"));
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", "wrong"))).StatusCode);
        clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", "wrong"))).StatusCode);
        clock.Advance(TimeSpan.FromHours(3) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", "wrong"))).StatusCode);
        clock.Advance(TimeSpan.FromHours(6) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.Locked, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", "wrong"))).StatusCode);

        // Now ADMIN002 is the sole remaining unlocked admin: failures past Stage 3 cap at 6h backoff (429), never 423.
        for (var i = 0; i < 3; i++)
        {
            var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN002", "wrong"));
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN002", "wrong"))).StatusCode);
        clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN002", "wrong"))).StatusCode);
        clock.Advance(TimeSpan.FromHours(3) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN002", "wrong"))).StatusCode);

        // Attempt 7 (past 6h stage): capped at 6h temporary backoff instead of permanent lock.
        clock.Advance(TimeSpan.FromHours(6) + TimeSpan.FromSeconds(1));
        var capped = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN002", "wrong"));
        Assert.Equal(HttpStatusCode.TooManyRequests, capped.StatusCode);
        Assert.Equal("21600", capped.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());

        // After the 6h backoff expires, ADMIN002 can sign in with the correct password.
        clock.Advance(TimeSpan.FromHours(6) + TimeSpan.FromSeconds(1));
        var recovered = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN002", admin2Pass));
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
    }

    private sealed class MutableTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _utcNow = start;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }
}
