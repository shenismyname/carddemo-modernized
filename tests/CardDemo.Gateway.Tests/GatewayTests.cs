using System.Net;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Yarp.ReverseProxy.Configuration;

namespace CardDemo.Gateway.Tests;

public sealed class GatewayTests
{
    private sealed class GatewayWebApplicationFactory(IDictionary<string, string?>? overrides = null)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            if (overrides is not null)
            {
                foreach (var (key, value) in overrides)
                {
                    builder.UseSetting(key, value);
                }
            }
        }
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthy_WithoutOptionalRedisOrJwt()
    {
        await using var factory = new GatewayWebApplicationFactory(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = "",
            ["Jwt:SigningKey"] = ""
        });

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal("Healthy", body);

        Assert.Null(factory.Services.GetService<ICacheService>());
        Assert.Null(factory.Services.GetService<IAuthenticationSchemeProvider>());
    }

    [Fact]
    public void ReverseProxy_ConfiguresAllSpecRoutesAndClusters()
    {
        using var factory = new GatewayWebApplicationFactory();
        _ = factory.CreateClient();

        var configProvider = factory.Services.GetRequiredService<IProxyConfigProvider>();
        var config = configProvider.GetConfig();

        var expectedRoutes = new Dictionary<string, (string ClusterId, string Path)>
        {
            ["identity-auth"] = ("identity", "/api/auth/{**catch-all}"),
            ["identity-users"] = ("identity", "/api/users/{**catch-all}"),
            ["accounts"] = ("account", "/api/accounts/{**catch-all}"),
            ["customers"] = ("account", "/api/customers/{**catch-all}"),
            ["cards"] = ("card", "/api/cards/{**catch-all}"),
            ["transactions"] = ("transaction", "/api/transactions/{**catch-all}"),
            ["payments"] = ("payment", "/api/payments/{**catch-all}"),
            ["reports"] = ("reporting", "/api/reports/{**catch-all}"),
            ["statements"] = ("reporting", "/api/statements/{**catch-all}")
        };

        Assert.Equal(expectedRoutes.Count, config.Routes.Count);
        foreach (var (routeId, (expectedCluster, expectedPath)) in expectedRoutes)
        {
            var route = Assert.Single(config.Routes, r => r.RouteId == routeId);
            Assert.Equal(expectedCluster, route.ClusterId);
            Assert.Equal(expectedPath, route.Match.Path);
        }

        var expectedClusters = new Dictionary<string, string>
        {
            ["identity"] = "http://localhost:5001",
            ["account"] = "http://localhost:5002",
            ["card"] = "http://localhost:5003",
            ["transaction"] = "http://localhost:5004",
            ["payment"] = "http://localhost:5005",
            ["reporting"] = "http://localhost:5006"
        };

        Assert.Equal(expectedClusters.Count, config.Clusters.Count);
        foreach (var (clusterId, expectedAddress) in expectedClusters)
        {
            var cluster = Assert.Single(config.Clusters, c => c.ClusterId == clusterId);
            Assert.NotNull(cluster.Destinations);
            Assert.True(cluster.Destinations.TryGetValue("d1", out var dest));
            Assert.Equal(expectedAddress, dest.Address);
        }
    }

    [Fact]
    public async Task Startup_RegistersJwtAuthAndPolicies_WhenSigningKeyConfigured()
    {
        var signingKey = $"TestGatewaySigningKey-{Guid.NewGuid():N}-32chars";
        await using var factory = new GatewayWebApplicationFactory(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = signingKey
        });

        using var client = factory.CreateClient();
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var schemeProvider = factory.Services.GetRequiredService<IAuthenticationSchemeProvider>();
        var bearerScheme = await schemeProvider.GetSchemeAsync(JwtBearerDefaults.AuthenticationScheme);
        Assert.NotNull(bearerScheme);

        var policyProvider = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        Assert.NotNull(await policyProvider.GetPolicyAsync(CardDemoPolicies.AdminOnly));
        Assert.NotNull(await policyProvider.GetPolicyAsync(CardDemoPolicies.AuthenticatedUser));
    }

    [Fact]
    public void Startup_ThrowsInvalidOperationException_WhenJwtSigningKeyTooShort()
    {
        using var factory = new GatewayWebApplicationFactory(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "too-short-key"
        });

        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    [Fact]
    public async Task Startup_RegistersRedisCache_WhenRedisConnectionStringConfigured()
    {
        await using var factory = new GatewayWebApplicationFactory(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = "localhost:6379,abortConnect=false"
        });

        using var client = factory.CreateClient();
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var cacheService = factory.Services.GetService<ICacheService>();
        Assert.IsType<RedisCacheService>(cacheService);
    }
}
