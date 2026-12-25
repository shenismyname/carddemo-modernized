using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Endpoints;
using CardDemo.Identity.Api.Entities;
using CardDemo.Identity.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IMenuService, MenuService>();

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

var app = builder.Build();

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
