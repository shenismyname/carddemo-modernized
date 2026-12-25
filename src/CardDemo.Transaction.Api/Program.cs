using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.Transaction.Api.Consumers;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Endpoints;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddDbContext<TransactionDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IInboxStore, EfInboxStore<TransactionDbContext>>();
builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<CardUpsertedConsumer>();
    bus.AddConsumer<CardXrefUpsertedConsumer>();
}, endpointPrefix: "transaction");
builder.Services.AddCardDemoOutboxPublisher<TransactionDbContext>(builder.Configuration);
builder.Services.AddCardDemoJwtAuth(builder.Configuration);

var app = builder.Build();

await TransactionDbInitializer.InitializeAsync(app.Services);

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Transaction.Api", status = "ok" }));
app.MapTransactionReferenceEndpoints();
app.MapTransactionEndpoints();

app.Run();

public partial class Program;
