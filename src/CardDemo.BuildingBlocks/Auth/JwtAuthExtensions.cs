using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CardDemo.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace CardDemo.BuildingBlocks.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "CardDemo.Identity";
    public string Audience { get; set; } = "CardDemo";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public static class JwtAuthServiceCollectionExtensions
{
    public static IServiceCollection AddCardDemoJwtAuth(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(JwtOptions.SectionName);
        services.Configure<JwtOptions>(section);

        var jwt = section.Get<JwtOptions>() ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey must be configured with at least 32 characters.");
        }

        var keyBytes = Encoding.UTF8.GetBytes(jwt.SigningKey);

        services.TryAddScoped<ITokenRevocationStore, RedisTokenRevocationStore>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    RoleClaimType = ClaimTypes.Role
                };

                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var revocationStore = context.HttpContext.RequestServices.GetService<ITokenRevocationStore>();
                        if (revocationStore is null)
                        {
                            return;
                        }

                        var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
                            ?? context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
                        if (string.IsNullOrWhiteSpace(userId))
                        {
                            return;
                        }

                        var issuedAtMs = ExtractIssuedAtUnixMs(context.Principal, context.SecurityToken);
                        if (await revocationStore.IsTokenRevokedAsync(userId, issuedAtMs, context.HttpContext.RequestAborted))
                        {
                            context.Fail("Token has been revoked.");
                        }
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(CardDemoPolicies.AdminOnly, p => p.RequireRole(CardDemoRoles.Admin))
            .AddPolicy(CardDemoPolicies.AuthenticatedUser, p => p.RequireAuthenticatedUser());

        return services;
    }

    private static long ExtractIssuedAtUnixMs(ClaimsPrincipal? principal, SecurityToken? securityToken)
    {
        var iatMsRaw = principal?.FindFirstValue("iat_ms");
        if (long.TryParse(iatMsRaw, out var iatMs))
        {
            return iatMs;
        }

        var iatRaw = principal?.FindFirstValue(JwtRegisteredClaimNames.Iat);
        if (long.TryParse(iatRaw, out var iatSeconds))
        {
            return iatSeconds * 1000L;
        }

        if (securityToken is not null && securityToken.ValidFrom != DateTime.MinValue)
        {
            var utc = DateTime.SpecifyKind(securityToken.ValidFrom, DateTimeKind.Utc);
            return new DateTimeOffset(utc).ToUnixTimeMilliseconds();
        }

        return 0L;
    }
}
