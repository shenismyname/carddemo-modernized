using System.Security.Cryptography;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace CardDemo.Identity.Api.Tests;

public sealed class IdentityWebApplicationFactory(
    IReadOnlyDictionary<string, string?>? extraSettings = null,
    TimeProvider? timeProvider = null)
    : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"identity-tests-{Guid.NewGuid():N}";
    private readonly string _signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Issuer", "CardDemo.Identity");
        builder.UseSetting("Jwt:Audience", "CardDemo");
        builder.UseSetting("Jwt:SigningKey", _signingKey);
        builder.UseSetting("Jwt:AccessTokenMinutes", "15");
        builder.UseSetting("Jwt:RefreshTokenDays", "7");

        if (extraSettings is not null)
        {
            foreach (var (key, value) in extraSettings)
            {
                builder.UseSetting(key, value);
            }
        }

        builder.ConfigureServices(services =>
        {
            // Remove background services (MassTransit bus + OutboxPublisher) so tests run without RabbitMQ.
            var hostedServices = services
                .Where(d => d.ServiceType == typeof(IHostedService))
                .ToList();
            foreach (var descriptor in hostedServices)
            {
                services.Remove(descriptor);
            }

            // Replace Npgsql DbContext with EF Core InMemory.
            var dbDescriptors = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<IdentityDbContext>)
                    || d.ServiceType == typeof(IdentityDbContext)
                    || (d.ServiceType.IsGenericType && d.ServiceType.GetGenericTypeDefinition().Name.Contains("IDbContextOptionsConfiguration")))
                .ToList();
            foreach (var descriptor in dbDescriptors)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<IdentityDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            // Replace Redis distributed cache with in-memory distributed cache.
            services.RemoveAll<IDistributedCache>();
            services.AddSingleton<IDistributedCache, MemoryDistributedCache>();
            services.RemoveAll<ICacheService>();
            services.AddScoped<ICacheService, RedisCacheService>();

            if (timeProvider is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(timeProvider);
            }
        });
    }

    public async Task SeedUserAsync(string userId, string firstName, string lastName, string password, char userType)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var user = new User
        {
            UserId = userId.Trim().ToUpperInvariant(),
            FirstName = firstName,
            LastName = lastName,
            UserType = char.ToUpperInvariant(userType)
        };
        user.PasswordHash = hasher.HashPassword(user, password);

        db.Users.Add(user);
        await db.SaveChangesAsync();
    }
}
