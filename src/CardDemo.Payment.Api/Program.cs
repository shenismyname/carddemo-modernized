using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.Payment.Api.Consumers;
using CardDemo.Payment.Api.Data;
using CardDemo.Payment.Api.Endpoints;
using MassTransit;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IInboxStore, EfInboxStore<PaymentDbContext>>();
builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<AccountUpsertedConsumer>().Endpoint(e => e.Name = "payment-account-upserted");
    bus.AddConsumer<TransactionPostedConsumer>().Endpoint(e => e.Name = "payment-transaction-posted");
});
builder.Services.AddCardDemoOutboxPublisher<PaymentDbContext>(builder.Configuration);
builder.Services.AddCardDemoJwtAuth(builder.Configuration);

var app = builder.Build();

await PaymentDbInitializer.InitializeAsync(app.Services);

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Payment.Api", status = "ok" }));
app.MapPaymentEndpoints();

app.Run();

public partial class Program;
