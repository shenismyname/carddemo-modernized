using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration);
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
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Transaction.Api", status = "ok" }));

app.Run();
