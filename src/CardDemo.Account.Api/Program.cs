using CardDemo.Account.Api.Consumers;
using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Endpoints;
using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var jwtEnabled = !string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]);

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
});
builder.Services.AddCardDemoOutboxPublisher<AccountDbContext>(builder.Configuration);

if (jwtEnabled)
{
    builder.Services.AddCardDemoJwtAuth(builder.Configuration);
}

var app = builder.Build();

if (jwtEnabled)
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Account.Api", status = "ok" }));
app.MapAccountEndpoints(requireAuth: jwtEnabled);
app.MapCustomerEndpoints(requireAuth: jwtEnabled);

app.Run();

public partial class Program;
