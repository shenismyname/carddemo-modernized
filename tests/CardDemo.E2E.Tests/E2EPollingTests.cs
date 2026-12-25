using Xunit;

namespace CardDemo.E2E.Tests;

public sealed class E2EPollingTests
{
    [Fact]
    public async Task WaitUntilAsync_ReturnsValueOnceProbeBecomesReady()
    {
        var attempts = 0;

        var result = await E2EPolling.WaitUntilAsync(
            _ =>
            {
                attempts++;
                return Task.FromResult(attempts < 3
                    ? PollResult<string>.Pending($"attempt {attempts}")
                    : PollResult<string>.Ready("done"));
            },
            timeout: TimeSpan.FromSeconds(2),
            interval: TimeSpan.FromMilliseconds(10),
            description: "transient probe");

        Assert.Equal("done", result);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task WaitUntilAsync_ThrowsTimeoutExceptionWithLastDiagnostic()
    {
        var ex = await Assert.ThrowsAsync<TimeoutException>(() =>
            E2EPolling.WaitUntilAsync(
                _ => Task.FromResult(PollResult<string>.Pending("still-waiting")),
                timeout: TimeSpan.FromMilliseconds(50),
                interval: TimeSpan.FromMilliseconds(10),
                description: "never-ready probe"));

        Assert.Contains("never-ready probe", ex.Message);
        Assert.Contains("still-waiting", ex.Message);
    }

    [Theory]
    [InlineData("http://localhost:5000")]
    [InlineData("http://127.0.0.1:5000")]
    [InlineData("https://gateway.example.com")]
    public void ValidateGatewayUri_AllowsLoopbackHttpAndRemoteHttps(string url)
    {
        var uri = E2EConfiguration.ValidateGatewayUri(url);
        Assert.NotNull(uri);
    }

    [Theory]
    [InlineData("http://gateway.example.com")]
    [InlineData("http://10.0.0.5:5000")]
    public void ValidateGatewayUri_RejectsRemotePlaintextHttp(string url)
    {
        Assert.Throws<InvalidOperationException>(() => E2EConfiguration.ValidateGatewayUri(url));
    }
}
