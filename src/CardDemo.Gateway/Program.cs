using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Redis")))
{
    builder.Services.AddCardDemoRedisCache(builder.Configuration);
}

if (!string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
{
    builder.Services.AddCardDemoJwtAuth(builder.Configuration);
}

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapHealthChecks("/health");
app.MapReverseProxy();

app.Run();

public partial class Program;
