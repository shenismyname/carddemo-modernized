using System.Threading.RateLimiting;
using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Endpoints;
using CardDemo.Identity.Api.Entities;
using CardDemo.Identity.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IMenuService, MenuService>();

var loginPermitLimit = builder.Configuration.GetValue("Identity:LoginRateLimit:PermitLimit", 30);
var loginWindowSeconds = builder.Configuration.GetValue("Identity:LoginRateLimit:WindowSeconds", 60);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Too many sign-in requests. Please wait and try again." },
            cancellationToken);
    };
    options.AddPolicy("login", httpContext =>
    {
        var forwardedFor = httpContext.Request.Headers["X-Forwarded-For"].LastOrDefault();
        var clientIp = !string.IsNullOrWhiteSpace(forwardedFor)
            ? forwardedFor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault()
              ?? httpContext.Connection.RemoteIpAddress?.ToString()
              ?? "local"
            : httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, loginPermitLimit),
                Window = TimeSpan.FromSeconds(Math.Max(1, loginWindowSeconds)),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration);
builder.Services.AddCardDemoOutboxPublisher<IdentityDbContext>(builder.Configuration);

var hasJwtSigningKey = !string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]);
if (hasJwtSigningKey)
{
    builder.Services.AddCardDemoJwtAuth(builder.Configuration);
}
else
{
    builder.Services.AddScoped<ITokenRevocationStore, RedisTokenRevocationStore>();
}

var app = builder.Build();

app.UseRateLimiter();

if (hasJwtSigningKey)
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Identity.Api", status = "ok" }));
app.MapAuthEndpoints();
app.MapUserEndpoints();

await IdentityDbInitializer.InitializeAsync(app.Services, app.Configuration);

app.Run();

public partial class Program;
