namespace CardDemo.Seed.Seeders;

public sealed record ServiceSeedResult(
    string ServiceName,
    IReadOnlyDictionary<string, int> ActualCounts,
    IReadOnlyDictionary<string, int> ExpectedMinimumCounts)
{
    public bool CountsMatchMinimums =>
        ExpectedMinimumCounts.All(kvp =>
            ActualCounts.TryGetValue(kvp.Key, out var actual) && actual >= kvp.Value);
}

public interface IServiceSeeder
{
    string ServiceName { get; }
    Task<ServiceSeedResult> SeedAsync(
        SeedDataset dataset,
        SeedDataOptions options,
        CancellationToken cancellationToken = default);
}
