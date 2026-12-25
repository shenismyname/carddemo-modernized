using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using CardDemo.Identity.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Identity.Api.Data;

public static class IdentityDbInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        await db.Database.EnsureCreatedAsync(cancellationToken);

        var bootstrapUserId = configuration["Identity:BootstrapAdmin:UserId"]?.Trim().ToUpperInvariant();
        var bootstrapPassword = configuration["Identity:BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(bootstrapUserId) || string.IsNullOrWhiteSpace(bootstrapPassword))
        {
            return;
        }

        var hasAnyAdmin = await db.Users.AnyAsync(u => u.UserType == 'A', cancellationToken);
        if (hasAnyAdmin)
        {
            return;
        }

        var firstName = configuration["Identity:BootstrapAdmin:FirstName"]?.Trim();
        var lastName = configuration["Identity:BootstrapAdmin:LastName"]?.Trim();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var admin = new User
        {
            UserId = bootstrapUserId[..Math.Min(bootstrapUserId.Length, 8)],
            FirstName = string.IsNullOrWhiteSpace(firstName) ? "System" : firstName[..Math.Min(firstName.Length, 20)],
            LastName = string.IsNullOrWhiteSpace(lastName) ? "Admin" : lastName[..Math.Min(lastName.Length, 20)],
            UserType = 'A'
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, bootstrapPassword);

        db.Users.Add(admin);
        db.EnqueueOutbox(new IdentityUserCreated(admin.UserId, admin.FirstName, admin.LastName, admin.UserType));
        await db.SaveChangesAsync(cancellationToken);
    }
}
