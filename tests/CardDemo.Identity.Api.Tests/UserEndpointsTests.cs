using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CardDemo.Contracts;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Identity.Api.Tests;

public sealed class UserEndpointsTests
{
    [Fact]
    public async Task UsersEndpoints_RequireAdminRole()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var userCred = $"User-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("USER0010", "Regular", "User", userCred, 'U');

        using var client = factory.CreateClient();

        // Unauthenticated -> 401
        var unauthResp = await client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // Regular user -> 403
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("USER0010", userCred));
        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var forbiddenResp = await client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);
    }

    [Fact]
    public async Task Admin_CanCreateListUpdateAndDeleteUser_WithOutboxEvents()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var adminCred = $"Admin-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("ADMIN001", "Root", "Admin", adminCred, 'A');

        using var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", adminCred));
        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        // Create
        var newUserCred = $"New-{Guid.NewGuid():N}";
        var createResp = await client.PostAsJsonAsync("/api/users", new CreateUserRequest(
            "usr100",
            "Grace",
            "Hopper",
            newUserCred,
            "U"));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<UserDto>();
        Assert.NotNull(created);
        Assert.Equal("USR100", created.UserId);
        Assert.Equal(CardDemoRoles.User, created.Role);

        // Duplicate create -> 409 Conflict
        var dupResp = await client.PostAsJsonAsync("/api/users", new CreateUserRequest(
            "USR100",
            "Grace",
            "Hopper",
            newUserCred,
            "U"));
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // List with search
        var listResp = await client.GetAsync("/api/users?page=1&pageSize=10&search=USR100");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var paged = await listResp.Content.ReadFromJsonAsync<PagedUsersResponse>();
        Assert.NotNull(paged);
        Assert.Single(paged.Items);
        Assert.Equal("USR100", paged.Items[0].UserId);

        // Update
        var updateResp = await client.PutAsJsonAsync("/api/users/USR100", new UpdateUserRequest(
            "Grace",
            "Murray",
            null,
            "A"));
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<UserDto>();
        Assert.NotNull(updated);
        Assert.Equal("Murray", updated.LastName);
        Assert.Equal("A", updated.UserType);
        Assert.Equal(CardDemoRoles.Admin, updated.Role);

        // Delete
        var deleteResp = await client.DeleteAsync("/api/users/USR100");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var getAfterDelete = await client.GetAsync("/api/users/USR100");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);

        // Verify all three domain events were enqueued in outbox
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var eventTypes = await db.OutboxMessages
            .OrderBy(m => m.OccurredAt)
            .Select(m => m.EventType)
            .ToListAsync();

        Assert.Equal(["identity.user.created", "identity.user.updated", "identity.user.deleted"], eventTypes);
    }

    [Fact]
    public async Task CreateUser_ValidatesCobolFieldWidthsAndUserType()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var adminCred = $"Admin-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("ADMIN001", "Root", "Admin", adminCred, 'A');

        using var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", adminCred));
        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var tooLongId = await client.PostAsJsonAsync("/api/users", new CreateUserRequest(
            "TOOLONGID99", "First", "Last", "TempPass1", "U"));
        Assert.Equal(HttpStatusCode.BadRequest, tooLongId.StatusCode);

        var slashId = await client.PostAsJsonAsync("/api/users", new CreateUserRequest(
            "OPS/QA", "First", "Last", "TempPass1", "U"));
        Assert.Equal(HttpStatusCode.BadRequest, slashId.StatusCode);

        var invalidType = await client.PostAsJsonAsync("/api/users", new CreateUserRequest(
            "USR200", "First", "Last", "TempPass1", "X"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidType.StatusCode);
    }

    [Fact]
    public async Task PasswordReset_RevokesExistingRefreshTokens()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var adminCred = $"Admin-{Guid.NewGuid():N}";
        var userCred = $"User-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("ADMIN001", "Root", "Admin", adminCred, 'A');
        await factory.SeedUserAsync("USR300", "Ada", "Lovelace", userCred, 'U');

        using var userClient = factory.CreateClient();
        var userLogin = await userClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("USR300", userCred));
        var userAuth = await userLogin.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(userAuth);

        using var adminClient = factory.CreateClient();
        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", adminCred));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        var resetResp = await adminClient.PutAsJsonAsync("/api/users/USR300", new UpdateUserRequest(
            "Ada", "Lovelace", $"New-{Guid.NewGuid():N}", "U"));
        Assert.Equal(HttpStatusCode.OK, resetResp.StatusCode);

        var refreshResp = await userClient.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(userAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResp.StatusCode);
    }

    [Fact]
    public async Task LastAdmin_CannotBeDemotedOrDeleted()
    {
        await using var factory = new IdentityWebApplicationFactory();
        var adminCred = $"Admin-{Guid.NewGuid():N}";
        await factory.SeedUserAsync("ADMIN001", "Root", "Admin", adminCred, 'A');

        using var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN001", adminCred));
        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var demoteResp = await client.PutAsJsonAsync("/api/users/ADMIN001", new UpdateUserRequest("Root", "Admin", null, "U"));
        Assert.Equal(HttpStatusCode.BadRequest, demoteResp.StatusCode);

        var deleteResp = await client.DeleteAsync("/api/users/ADMIN001");
        Assert.Equal(HttpStatusCode.BadRequest, deleteResp.StatusCode);
    }
}
