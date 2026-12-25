using System.Diagnostics;

namespace CardDemo.E2E.Tests;

public sealed record PollResult<T>(bool IsReady, T? Value, string? Diagnostic = null)
{
    public static PollResult<T> Ready(T value) => new(true, value);

    public static PollResult<T> Pending(string diagnostic) => new(false, default, diagnostic);
}

public static class E2EPolling
{
    public static async Task<T> WaitUntilAsync<T>(
        Func<CancellationToken, Task<PollResult<T>>> probe,
        TimeSpan timeout,
        TimeSpan interval,
        string description,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        string? lastDiagnostic = null;
        var attempts = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempts++;

            var result = await probe(cancellationToken);
            if (result.IsReady)
            {
                return result.Value!;
            }

            lastDiagnostic = result.Diagnostic;

            if (stopwatch.Elapsed >= timeout)
            {
                throw new TimeoutException(
                    $"Timed out after {stopwatch.Elapsed.TotalSeconds:F1}s ({attempts} attempts) waiting for {description}. Last state: {lastDiagnostic ?? "none"}");
            }

            var remaining = timeout - stopwatch.Elapsed;
            var delay = remaining < interval ? remaining : interval;
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }
        }
    }
}
