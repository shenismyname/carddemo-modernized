using CardDemo.Account.Api.Consumers;
using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Endpoints;
using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddDbContext<AccountDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IInboxStore, EfInboxStore<AccountDbContext>>();
builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<TransactionPostedConsumer>();
    bus.AddConsumer<PaymentBillPaidConsumer>();
    bus.AddConsumer<AccountUpsertedCacheInvalidationConsumer>();
}, endpointPrefix: "account");
builder.Services.AddCardDemoOutboxPublisher<AccountDbContext>(builder.Configuration);
builder.Services.AddCardDemoJwtAuth(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
    }
}

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Account.Api", status = "ok" }));
app.MapAccountEndpoints();
app.MapCustomerEndpoints();

app.Run();

public partial class Program;
