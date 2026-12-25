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

        if (db.Database.IsRelational())
        {
            await BaselineLegacyEnsureCreatedSchemaAsync(db, cancellationToken);
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var bootstrapUserId = configuration["Identity:BootstrapAdmin:UserId"]?.Trim().ToUpperInvariant();
        var bootstrapPassword = configuration["Identity:BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(bootstrapUserId) || string.IsNullOrWhiteSpace(bootstrapPassword))
        {
            return;
        }

        if (bootstrapUserId.Length > 8 || !bootstrapUserId.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
        {
            throw new InvalidOperationException(
                "Identity:BootstrapAdmin:UserId must be at most 8 characters and contain only ASCII letters, digits, underscores, and hyphens.");
        }

        var hasAnyAdmin = await db.Users.AnyAsync(u => u.UserType == 'A', cancellationToken);
        if (hasAnyAdmin)
        {
            return;
        }

        var firstName = configuration["Identity:BootstrapAdmin:FirstName"]?.Trim();
        var lastName = configuration["Identity:BootstrapAdmin:LastName"]?.Trim();
        if (firstName?.Length > 20 || lastName?.Length > 20)
        {
            throw new InvalidOperationException(
                "Identity:BootstrapAdmin:FirstName and LastName must each be at most 20 characters.");
        }

        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var admin = new User
        {
            UserId = bootstrapUserId,
            FirstName = string.IsNullOrWhiteSpace(firstName) ? "System" : firstName,
            LastName = string.IsNullOrWhiteSpace(lastName) ? "Admin" : lastName,
            UserType = 'A'
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, bootstrapPassword);

        db.Users.Add(admin);
        db.EnqueueOutbox(new IdentityUserCreated(admin.UserId, admin.FirstName, admin.LastName, admin.UserType));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task BaselineLegacyEnsureCreatedSchemaAsync(
        IdentityDbContext db,
        CancellationToken cancellationToken)
    {
        if (db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) != true
            || !await db.Database.CanConnectAsync(cancellationToken))
        {
            return;
        }

        const string sql = """
            DO $$
            BEGIN
                IF to_regclass('public.users') IS NOT NULL THEN
                    CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                        "MigrationId" character varying(150) NOT NULL,
                        "ProductVersion" character varying(32) NOT NULL,
                        CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
                    );
                    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory") THEN
                        INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                        VALUES ('20261225072751_InitialIdentitySchema', '9.0.3')
                        ON CONFLICT DO NOTHING;
                    END IF;
                END IF;
            END $$;
            """;

        await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }
}
