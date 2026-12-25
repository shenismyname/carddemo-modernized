namespace CardDemo.Seed;

public enum SeedProjectionMode
{
    Direct = 0,
    Outbox = 1
}

public sealed class SeedDataOptions
{
    public const string SectionName = "SeedData";

    public bool Enabled { get; set; }
    public SeedProjectionMode ProjectionMode { get; set; } = SeedProjectionMode.Direct;
    public string? DefaultUserPassword { get; set; }

    public bool IsAllowedInEnvironment(string? environmentName) =>
        Enabled && !IsProductionEnvironment(environmentName);

    public static bool IsProductionEnvironment(string? environmentName) =>
        string.Equals(environmentName?.Trim(), "Production", StringComparison.OrdinalIgnoreCase);

    public static string ResolveEffectiveEnvironmentName(
        string? hostEnvironmentName,
        string? aspNetCoreEnvironment,
        string? dotnetEnvironment)
    {
        if (IsProductionEnvironment(hostEnvironmentName) ||
            IsProductionEnvironment(aspNetCoreEnvironment) ||
            IsProductionEnvironment(dotnetEnvironment))
        {
            return "Production";
        }

        return hostEnvironmentName ?? dotnetEnvironment ?? aspNetCoreEnvironment ?? string.Empty;
    }
}
