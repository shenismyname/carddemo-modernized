using CardDemo.BuildingBlocks.Caching;
using Microsoft.Extensions.Options;

namespace CardDemo.BuildingBlocks.Auth;

public interface ITokenRevocationStore
{
    Task RevokeUserTokensAsync(
        string userId,
        DateTimeOffset revokedAt,
        CancellationToken cancellationToken = default);

    Task<bool> IsTokenRevokedAsync(
        string userId,
        long tokenIssuedAtUnixMs,
        CancellationToken cancellationToken = default);
}

public sealed class RedisTokenRevocationStore(
    IOptions<JwtOptions> jwtOptions,
    ICacheService? cache = null) : ITokenRevocationStore
{
    private readonly TimeSpan _ttl = TimeSpan.FromMinutes(
        (jwtOptions.Value.AccessTokenMinutes > 0 ? jwtOptions.Value.AccessTokenMinutes : 15) + 2);

    public Task RevokeUserTokensAsync(
        string userId,
        DateTimeOffset revokedAt,
        CancellationToken cancellationToken = default)
    {
        if (cache is null || string.IsNullOrWhiteSpace(userId))
        {
            return Task.CompletedTask;
        }

        return cache.SetAsync(
            CacheKeys.RevokedUser(userId),
            revokedAt.ToUnixTimeMilliseconds(),
            _ttl,
            cancellationToken);
    }

    public async Task<bool> IsTokenRevokedAsync(
        string userId,
        long tokenIssuedAtUnixMs,
        CancellationToken cancellationToken = default)
    {
        if (cache is null || string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        var revokedAtMs = await cache.GetAsync<long?>(CacheKeys.RevokedUser(userId), cancellationToken);
        return revokedAtMs is not null && tokenIssuedAtUnixMs <= revokedAtMs.Value;
    }
}
