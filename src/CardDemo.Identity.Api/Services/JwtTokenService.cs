using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CardDemo.BuildingBlocks.Auth;
using CardDemo.Contracts;
using CardDemo.Identity.Api.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CardDemo.Identity.Api.Services;

public sealed record IssuedAccessToken(string Token, DateTimeOffset ExpiresAt);

public sealed record IssuedRefreshToken(string PlaintextToken, string TokenHash, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    IssuedAccessToken GenerateAccessToken(User user, DateTimeOffset now);
    IssuedRefreshToken GenerateRefreshToken(DateTimeOffset now);
    string HashRefreshToken(string plaintextToken);
}

public sealed class JwtTokenService(IOptions<JwtOptions> options) : ITokenService
{
    private readonly JwtOptions _options = options.Value;

    public IssuedAccessToken GenerateAccessToken(User user, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(_options.SigningKey) || _options.SigningKey.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be configured with at least 32 characters.");
        }

        var role = CardDemoRoles.FromLegacyUserType(user.UserType);
        var expiresAt = now.AddMinutes(_options.AccessTokenMinutes > 0 ? _options.AccessTokenMinutes : 15);
        var fullName = $"{user.FirstName} {user.LastName}".Trim();

        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.UserId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new("iat_ms", now.ToUnixTimeMilliseconds().ToString(), ClaimValueTypes.Integer64),
            new(ClaimTypes.NameIdentifier, user.UserId),
            new(ClaimTypes.Name, string.IsNullOrEmpty(fullName) ? user.UserId : fullName),
            new(ClaimTypes.GivenName, user.FirstName),
            new(ClaimTypes.Surname, user.LastName),
            new(ClaimTypes.Role, role),
            new("user_type", char.ToUpperInvariant(user.UserType).ToString())
        ];

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var descriptor = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var token = new JwtSecurityTokenHandler().WriteToken(descriptor);
        return new IssuedAccessToken(token, expiresAt);
    }

    public IssuedRefreshToken GenerateRefreshToken(DateTimeOffset now)
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var plaintext = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var days = _options.RefreshTokenDays > 0 ? _options.RefreshTokenDays : 7;
        return new IssuedRefreshToken(plaintext, HashRefreshToken(plaintext), now.AddDays(days));
    }

    public string HashRefreshToken(string plaintextToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(plaintextToken));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
