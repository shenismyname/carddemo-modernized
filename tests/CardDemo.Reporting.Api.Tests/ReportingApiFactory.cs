using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using CardDemo.Reporting.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace CardDemo.Reporting.Api.Tests;

public sealed class ReportingApiFactory(
    DateTimeOffset? fixedUtcNow = null,
    string? jwtSigningKey = null) : WebApplicationFactory<Program>
{
    public string SigningKey { get; } = jwtSigningKey ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public string DatabaseName { get; } = $"reporting-tests-{Guid.NewGuid():N}";
    public DateTimeOffset FixedUtcNow { get; } = fixedUtcNow ?? new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:SigningKey", SigningKey);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));

            services.RemoveAll<IDbContextOptionsConfiguration<ReportingDbContext>>();
            services.RemoveAll<DbContextOptions<ReportingDbContext>>();
            services.RemoveAll<ReportingDbContext>();
            services.AddDbContext<ReportingDbContext>(options =>
                options.UseInMemoryDatabase(DatabaseName));

            services.RemoveAll<IDistributedCache>();
            services.AddSingleton<IDistributedCache, MemoryDistributedCache>();

            var hostedToRemove = services
                .Where(d => d.ServiceType == typeof(IHostedService) &&
                            (d.ImplementationType == typeof(OutboxPublisherService<ReportingDbContext>) ||
                             (d.ImplementationType?.Namespace?.StartsWith("MassTransit", StringComparison.Ordinal) ?? false)))
                .ToList();
            foreach (var descriptor in hostedToRemove)
            {
                services.Remove(descriptor);
            }
        });
    }

    public HttpClient CreateAuthenticatedClient(string userId = "USER0001", string role = CardDemoRoles.User)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateJwt(SigningKey, userId, role));
        return client;
    }

    public static string CreateJwt(string signingKey, string userId, string role)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "CardDemo.Identity",
            audience: "CardDemo",
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, role)
            ],
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
