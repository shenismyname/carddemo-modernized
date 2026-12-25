using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.Contracts;
using CardDemo.Identity.Api.Dtos;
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
}
