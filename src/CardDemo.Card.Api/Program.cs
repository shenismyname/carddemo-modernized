using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.Card.Api.Consumers;
using CardDemo.Card.Api.Data;
using CardDemo.Card.Api.Endpoints;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddDbContext<CardDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IInboxStore, EfInboxStore<CardDbContext>>();
builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<AccountUpsertedConsumer>();
    bus.AddConsumer<CardUpsertedCacheInvalidationConsumer>();
    bus.AddConsumer<CardXrefUpsertedCacheInvalidationConsumer>();
}, endpointPrefix: "card");
builder.Services.AddCardDemoOutboxPublisher<CardDbContext>(builder.Configuration);
builder.Services.AddCardDemoJwtAuth(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CardDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
    }
}

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Card.Api", status = "ok" }));
app.MapCardEndpoints();

app.Run();

public partial class Program;
