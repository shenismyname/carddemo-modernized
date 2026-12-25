using CardDemo.Account.Api.Data;
using CardDemo.Card.Api.Data;
using CardDemo.Identity.Api.Data;
using CardDemo.Identity.Api.Entities;
using CardDemo.Payment.Api.Data;
using CardDemo.Reporting.Api.Data;
using CardDemo.Seed;
using CardDemo.Seed.Seeders;
using CardDemo.Transaction.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

var options = new SeedDataOptions();
builder.Configuration.GetSection(SeedDataOptions.SectionName).Bind(options);

var environmentName = SeedDataOptions.ResolveEffectiveEnvironmentName(
    builder.Environment.EnvironmentName,
    Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
    Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"));
if (args.Contains("--enabled", StringComparer.OrdinalIgnoreCase))
{
    options.Enabled = true;
}

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services.AddDbContext<IdentityDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Identity")));
builder.Services.AddDbContext<AccountDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Account")));
builder.Services.AddDbContext<CardDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Card")));
builder.Services.AddDbContext<TransactionDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Transaction")));
builder.Services.AddDbContext<PaymentDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Payment")));
builder.Services.AddDbContext<ReportingDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Reporting")));

builder.Services.AddScoped<IServiceSeeder, IdentitySeeder>();
builder.Services.AddScoped<IServiceSeeder, AccountSeeder>();
builder.Services.AddScoped<IServiceSeeder, CardSeeder>();
builder.Services.AddScoped<IServiceSeeder, TransactionSeeder>();
builder.Services.AddScoped<IServiceSeeder, PaymentSeeder>();
builder.Services.AddScoped<IServiceSeeder, ReportingSeeder>();
builder.Services.AddScoped<SeedOrchestrator>();

using var host = builder.Build();
using var scope = host.Services.CreateScope();

var orchestrator = scope.ServiceProvider.GetRequiredService<SeedOrchestrator>();
var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CardDemo.Seed");

var report = await orchestrator.RunAsync(options, environmentName);
if (!report.Executed)
{
    logger.LogInformation("Seed run skipped: {SkipReason}", report.SkipReason);
    return 0;
}

logger.LogInformation("Seed run completed successfully across {Count} service databases.", report.Results.Count);
return 0;
