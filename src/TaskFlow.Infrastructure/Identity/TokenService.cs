using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Infrastructure.Identity;

/// <inheritdoc cref="ITokenService"/>
public sealed class TokenService : ITokenService
{
    private readonly JwtSettings _settings;
    private readonly TimeProvider _time;
    private readonly SigningCredentials _signingCredentials;

    public TokenService(IOptions<JwtSettings> settings, TimeProvider time)
    {
        _settings = settings.Value;
        _time = time;

        if (string.IsNullOrWhiteSpace(_settings.SigningKey)
            || Encoding.UTF8.GetByteCount(_settings.SigningKey) < 32)
        {
            // Fail loudly at construction rather than minting weak/insecure tokens.
            throw new InvalidOperationException(
                "JWT signing key is missing or too short: it must be at least 32 bytes " +
                "(256 bits) for HMAC-SHA256. Configure it via user-secrets or an environment variable.");
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public AccessTokenResult CreateAccessToken(Guid userId, string email, Guid tenantId, TenantRole role)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_settings.AccessTokenMinutes);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(TaskFlowClaimTypes.TenantId, tenantId.ToString()),
            new Claim(TaskFlowClaimTypes.Role, role.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: _signingCredentials);

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        return new AccessTokenResult(jwt, expires);
    }

    public RefreshTokenResult CreateRefreshToken()
    {
        var now = _time.GetUtcNow().UtcDateTime;

        // 256 bits of cryptographic randomness — unguessable, so storing only its
        // hash is enough (unlike low-entropy passwords, no slow KDF is needed).
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        return new RefreshTokenResult(raw, Hash(raw), now.AddDays(_settings.RefreshTokenDays));
    }

    public string Hash(string rawRefreshToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawRefreshToken));
        return Convert.ToHexString(bytes);
    }
}
