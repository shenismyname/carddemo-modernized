using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.Transaction.Api.Batch;
using CardDemo.Transaction.Api.Consumers;
using CardDemo.Transaction.Api.Data;
using CardDemo.Transaction.Api.Endpoints;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHealthChecks();
builder.Services.AddDbContext<TransactionDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IInboxStore, EfInboxStore<TransactionDbContext>>();
builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<CardUpsertedConsumer>();
    bus.AddConsumer<CardXrefUpsertedConsumer>();
    bus.AddConsumer<AccountUpsertedConsumer>();
}, endpointPrefix: "transaction");
builder.Services.AddCardDemoOutboxPublisher<TransactionDbContext>(builder.Configuration);
builder.Services.AddCardDemoJwtAuth(builder.Configuration);

builder.Services.Configure<TransactionBatchOptions>(
    builder.Configuration.GetSection(TransactionBatchOptions.SectionName));
builder.Services.AddScoped<DailyPostingJob>();
builder.Services.AddScoped<InterestCalculationJob>();
builder.Services.AddHostedService<TransactionBatchSchedulerService>();

var app = builder.Build();

await TransactionDbInitializer.InitializeAsync(app.Services);

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Transaction.Api", status = "ok" }));
app.MapTransactionReferenceEndpoints();
app.MapTransactionEndpoints();
app.MapTransactionBatchEndpoints();

app.Run();

public partial class Program;
