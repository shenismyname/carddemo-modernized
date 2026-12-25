using Xunit;

namespace CardDemo.E2E.Tests;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class E2EFactAttribute : FactAttribute
{
    public const string EnableEnvVar = "CARDDEMO_E2E_ENABLED";

    public E2EFactAttribute()
    {
        var enabled = Environment.GetEnvironmentVariable(EnableEnvVar);
        if (!string.Equals(enabled, "true", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(enabled, "1", StringComparison.Ordinal))
        {
            Skip = $"Set {EnableEnvVar}=true with live Docker Compose infrastructure and running services to run E2E tests.";
        }
    }
}
