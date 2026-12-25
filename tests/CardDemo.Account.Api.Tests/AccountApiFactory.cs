using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using CardDemo.Account.Api.Data;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Contracts;
using MassTransit;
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

namespace CardDemo.Account.Api.Tests;

public sealed class AccountApiFactory(string? jwtSigningKey = null) : WebApplicationFactory<Program>
{
    public const string DefaultTestSigningKey = "carddemo-phase3-test-signing-key-32bytes!";

    public string SigningKey { get; } = jwtSigningKey ?? DefaultTestSigningKey;
    public string DatabaseName { get; } = $"account-tests-{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:SigningKey", SigningKey);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<AccountDbContext>>();
            services.RemoveAll<DbContextOptions<AccountDbContext>>();
            services.RemoveAll<AccountDbContext>();
            services.AddDbContext<AccountDbContext>(options =>
                options.UseInMemoryDatabase(DatabaseName));

            services.RemoveAll<IDistributedCache>();
            services.AddSingleton<IDistributedCache, MemoryDistributedCache>();

            // Remove background OutboxPublisherService and MassTransit hosted service so tests don't need RabbitMQ.
            var hostedToRemove = services
                .Where(d => d.ServiceType == typeof(IHostedService) &&
                            (d.ImplementationType == typeof(OutboxPublisherService<AccountDbContext>) ||
                             (d.ImplementationType?.Namespace?.StartsWith("MassTransit", StringComparison.Ordinal) ?? false)))
                .ToList();
            foreach (var descriptor in hostedToRemove)
            {
                services.Remove(descriptor);
            }
        });
    }

    public HttpClient CreateAuthenticatedClient(string userId = "ADMIN001", string role = CardDemoRoles.Admin)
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
}
