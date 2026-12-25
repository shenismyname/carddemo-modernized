using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts.Events;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Seed.Seeders;

public sealed class IdentitySeeder(
    IdentityDbContext db,
    IPasswordHasher<User> passwordHasher) : IServiceSeeder
{
    public string ServiceName => "carddemo_identity";

    public async Task<ServiceSeedResult> SeedAsync(
        SeedDataset dataset,
        SeedDataOptions options,
        CancellationToken cancellationToken = default)
    {
        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (string.IsNullOrWhiteSpace(options.DefaultUserPassword))
        {
            throw new InvalidOperationException(
                "SeedData:DefaultUserPassword must be configured before running IdentitySeeder.");
        }

        var password = options.DefaultUserPassword;

        foreach (var spec in dataset.Users)
        {
            var userId = spec.UserId.Trim().ToUpperInvariant();
            var existing = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);
            if (existing is null)
            {
                var user = new User
                {
                    UserId = userId,
                    FirstName = spec.FirstName,
                    LastName = spec.LastName,
                    UserType = char.ToUpperInvariant(spec.UserType),
                    FailedLoginAttempts = 0,
                    LockoutStage = 0,
                    LockoutUntil = null,
                    IsLocked = false
                };
                user.PasswordHash = passwordHasher.HashPassword(user, password);
                db.Users.Add(user);

                if (options.ProjectionMode == SeedProjectionMode.Outbox)
                {
                    db.EnqueueOutbox(new IdentityUserCreated(user.UserId, user.FirstName, user.LastName, user.UserType)
                    {
                        OccurredAt = dataset.SeedTimestamp
                    });
                }
            }
            else
            {
                existing.FirstName = spec.FirstName;
                existing.LastName = spec.LastName;
                existing.UserType = char.ToUpperInvariant(spec.UserType);
                if (string.IsNullOrWhiteSpace(existing.PasswordHash))
                {
                    existing.PasswordHash = passwordHasher.HashPassword(existing, password);
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var userCount = await db.Users.CountAsync(cancellationToken);
        return new ServiceSeedResult(
            ServiceName,
            new Dictionary<string, int> { ["users"] = userCount },
            new Dictionary<string, int> { ["users"] = dataset.Users.Count });
    }
}
