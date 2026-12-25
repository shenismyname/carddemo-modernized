namespace CardDemo.Seed;

public enum SeedProjectionMode
{
    Direct = 0,
    Outbox = 1
}

public sealed class SeedDataOptions
{
    public const string SectionName = "SeedData";
    public const string FallbackDevPassword = "DevSeedUser!2026";

    public bool Enabled { get; set; }
    public SeedProjectionMode ProjectionMode { get; set; } = SeedProjectionMode.Direct;
    public string DefaultUserPassword { get; set; } = FallbackDevPassword;

    public bool IsAllowedInEnvironment(string? environmentName) =>
        Enabled && !IsProductionEnvironment(environmentName);

    public static bool IsProductionEnvironment(string? environmentName) =>
        string.Equals(environmentName?.Trim(), "Production", StringComparison.OrdinalIgnoreCase);
}
