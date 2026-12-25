using CardDemo.BuildingBlocks.Auth;
using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Messaging;
using CardDemo.Reporting.Api.Batch;
using CardDemo.Reporting.Api.Consumers;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Endpoints;
using MassTransit;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHealthChecks();
builder.Services.AddDbContext<ReportingDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IInboxStore, EfInboxStore<ReportingDbContext>>();
builder.Services.AddCardDemoRedisCache(builder.Configuration);
builder.Services.AddCardDemoMessaging(builder.Configuration, bus =>
{
    bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter("reporting", includeNamespace: false));
    bus.AddConsumer<IdentityUserCreatedConsumer>();
    bus.AddConsumer<IdentityUserUpdatedConsumer>();
    bus.AddConsumer<IdentityUserDeletedConsumer>();
    bus.AddConsumer<AccountCustomerUpsertedConsumer>();
    bus.AddConsumer<AccountUpsertedConsumer>();
    bus.AddConsumer<CardUpsertedConsumer>();
    bus.AddConsumer<CardXrefUpsertedConsumer>();
    bus.AddConsumer<TransactionPostedConsumer>();
    bus.AddConsumer<PaymentBillPaidConsumer>();
    bus.AddConsumer<BatchPostingCompletedConsumer>();
});
builder.Services.AddCardDemoOutboxPublisher<ReportingDbContext>(builder.Configuration);
builder.Services.AddCardDemoJwtAuth(builder.Configuration);

builder.Services.Configure<ReportingBatchOptions>(
    builder.Configuration.GetSection(ReportingBatchOptions.SectionName));
builder.Services.AddScoped<StatementGenerationJob>();
builder.Services.AddHostedService<ReportingBatchSchedulerService>();

var app = builder.Build();

await ReportingDbInitializer.InitializeAsync(app.Services);

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "CardDemo.Reporting.Api", status = "ok" }));
app.MapReportEndpoints();
app.MapStatementEndpoints();
app.MapReportingBatchEndpoints();

app.Run();

public partial class Program;
