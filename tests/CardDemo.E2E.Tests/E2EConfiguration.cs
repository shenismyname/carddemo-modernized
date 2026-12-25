namespace CardDemo.E2E.Tests;

public sealed record E2EConfiguration(
    Uri GatewayUri,
    string UserId,
    string Password,
    TimeSpan PollTimeout,
    TimeSpan PollInterval,
    bool CheckServicePorts,
    IReadOnlyList<Uri> ServiceHealthUris)
{
    public static E2EConfiguration FromEnvironment()
    {
        var gatewayRaw = Environment.GetEnvironmentVariable("CARDDEMO_GATEWAY_URL");
        var gatewayUrl = string.IsNullOrWhiteSpace(gatewayRaw)
            ? "http://localhost:5000"
            : gatewayRaw.TrimEnd('/');

        var gatewayUri = ValidateGatewayUri(gatewayUrl);

        var userId = FirstNonEmpty(
            Environment.GetEnvironmentVariable("CARDDEMO_E2E_USER_ID"),
            Environment.GetEnvironmentVariable("Identity__BootstrapAdmin__UserId"),
            "ADMIN001");

        var password = FirstNonEmpty(
            Environment.GetEnvironmentVariable("CARDDEMO_E2E_PASSWORD"),
            Environment.GetEnvironmentVariable("Identity__BootstrapAdmin__Password"));

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "E2E credentials are required. Set CARDDEMO_E2E_PASSWORD or Identity__BootstrapAdmin__Password before running E2E tests.");
        }

        var timeoutSeconds = 30;
        var timeoutRaw = Environment.GetEnvironmentVariable("CARDDEMO_E2E_TIMEOUT_SECONDS");
        if (int.TryParse(timeoutRaw, out var parsedSeconds) && parsedSeconds > 0)
        {
            timeoutSeconds = parsedSeconds;
        }

        var checkServicePortsRaw = Environment.GetEnvironmentVariable("CARDDEMO_E2E_CHECK_SERVICE_PORTS");
        var checkServicePorts = !string.Equals(checkServicePortsRaw, "false", StringComparison.OrdinalIgnoreCase);

        var serviceHealthUris = new List<Uri>
        {
            new($"{gatewayUrl}/health"),
            new("http://localhost:5001/health"),
            new("http://localhost:5002/health"),
            new("http://localhost:5003/health"),
            new("http://localhost:5004/health"),
            new("http://localhost:5005/health"),
            new("http://localhost:5006/health")
        };

        return new E2EConfiguration(
            gatewayUri,
            userId,
            password,
            TimeSpan.FromSeconds(timeoutSeconds),
            TimeSpan.FromMilliseconds(250),
            checkServicePorts,
            serviceHealthUris);
    }

    public static Uri ValidateGatewayUri(string gatewayUrl)
    {
        if (!Uri.TryCreate($"{gatewayUrl.TrimEnd('/')}/", UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException($"Invalid CARDDEMO_GATEWAY_URL '{gatewayUrl}'.");
        }

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return uri;
        }

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) && uri.IsLoopback)
        {
            return uri;
        }

        throw new InvalidOperationException(
            $"Refusing to send E2E credentials over non-HTTPS URI '{gatewayUrl}'. Use https:// for non-loopback targets.");
    }

    private static string FirstNonEmpty(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate.Trim();
            }
        }

        return string.Empty;
    }
}
