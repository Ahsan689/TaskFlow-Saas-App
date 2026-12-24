using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Common.Interfaces;

/// <summary>
/// Issues the tokens the auth flow hands out: a short-lived signed access token
/// (a JWT carrying the user, tenant, and role) and an opaque refresh token.
///
/// <para>
/// A refresh token is a high-entropy random string. Only its <b>hash</b> is ever
/// stored, so the raw value is returned to the caller once (to give to the client)
/// and never persisted. <see cref="Hash"/> is used again on refresh to look the
/// stored token up by hash.
/// </para>
/// </summary>
public interface ITokenService
{
    /// <summary>Creates a signed JWT access token scoped to one tenant.</summary>
    AccessTokenResult CreateAccessToken(Guid userId, string email, Guid tenantId, TenantRole role);

    /// <summary>Creates a new refresh token: the raw value, its hash, and its expiry.</summary>
    RefreshTokenResult CreateRefreshToken();

    /// <summary>Hashes a raw refresh token for storage/lookup (never store the raw value).</summary>
    string Hash(string rawRefreshToken);
}

/// <summary>A signed access token and the instant it expires (UTC).</summary>
public sealed record AccessTokenResult(string Token, DateTime ExpiresAtUtc);

/// <summary>
/// A freshly minted refresh token: <see cref="RawToken"/> goes to the client once;
/// only <see cref="TokenHash"/> is stored.
/// </summary>
public sealed record RefreshTokenResult(string RawToken, string TokenHash, DateTime ExpiresAtUtc);
