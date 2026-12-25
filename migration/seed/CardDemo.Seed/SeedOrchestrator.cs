using CardDemo.Seed.Seeders;
using Microsoft.Extensions.Logging;

namespace CardDemo.Seed;

public sealed record SeedRunReport(
    bool Executed,
    string? SkipReason,
    IReadOnlyList<ServiceSeedResult> Results)
{
    public bool AllCountsVerified => Results.All(r => r.CountsMatchMinimums);
}

public sealed class SeedOrchestrator(
    IEnumerable<IServiceSeeder> seeders,
    ILogger<SeedOrchestrator> logger)
{
    public async Task<SeedRunReport> RunAsync(
        SeedDataOptions options,
        string? environmentName,
        SeedDataset? dataset = null,
        CancellationToken cancellationToken = default)
    {
        if (SeedDataOptions.IsProductionEnvironment(environmentName))
        {
            const string reason = "Seeding is disabled in Production environments.";
            logger.LogWarning("{Reason} Skipping seed run.", reason);
            return new SeedRunReport(false, reason, Array.Empty<ServiceSeedResult>());
        }

        if (!options.Enabled)
        {
            const string reason = "SeedData:Enabled is false.";
            logger.LogInformation("{Reason} Skipping seed run.", reason);
            return new SeedRunReport(false, reason, Array.Empty<ServiceSeedResult>());
        }

        if (string.IsNullOrWhiteSpace(options.DefaultUserPassword))
        {
            throw new InvalidOperationException(
                "SeedData:DefaultUserPassword must be configured when SeedData:Enabled is true.");
        }

        var effectiveDataset = dataset ?? SeedDataset.CreateDefault();
        var results = new List<ServiceSeedResult>();

        foreach (var seeder in seeders)
        {
            logger.LogInformation("Seeding {ServiceName} (ProjectionMode={ProjectionMode})...",
                seeder.ServiceName, options.ProjectionMode);

            var result = await seeder.SeedAsync(effectiveDataset, options, cancellationToken);
            results.Add(result);

            if (!result.CountsMatchMinimums)
            {
                throw new InvalidOperationException(
                    $"Post-seed row-count verification failed for {result.ServiceName}.");
            }

            var summary = string.Join(", ", result.ActualCounts.Select(kvp => $"{kvp.Key}={kvp.Value}"));
            logger.LogInformation("Seeded {ServiceName}: {Summary}", result.ServiceName, summary);
        }

        return new SeedRunReport(true, null, results);
    }
}
