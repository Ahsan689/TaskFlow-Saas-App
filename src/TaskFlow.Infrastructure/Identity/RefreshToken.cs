namespace TaskFlow.Infrastructure.Identity;

/// <summary>
/// A persisted refresh token, used to obtain new access tokens without re-login.
///
/// <para>
/// Security notes:
/// <list type="bullet">
///   <item>Only a <b>hash</b> of the token is stored (<see cref="TokenHash"/>), so a
///   database leak does not expose usable tokens.</item>
///   <item>Refresh is <b>rotating</b>: using a token revokes it and issues a new one
///   (<see cref="ReplacedByTokenHash"/> links the chain), which lets reuse of a
///   stolen, already-rotated token be detected.</item>
///   <item>It is <b>not</b> tenant-owned (no tenant query filter): the refresh
///   endpoint runs before a tenant context exists, and lookup is by the secret hash.
///   <see cref="TenantId"/> records which tenant the issued access token was scoped
///   to, so rotation stays on the same tenant.</item>
/// </list>
/// </para>
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>The user this token authenticates.</summary>
    public Guid UserId { get; set; }

    /// <summary>The tenant the paired access token is scoped to.</summary>
    public Guid TenantId { get; set; }

    /// <summary>A hash of the opaque token value — never the raw token.</summary>
    public string TokenHash { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>Set when the token is rotated or explicitly revoked (logout).</summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>The hash of the token that replaced this one on rotation, if any.</summary>
    public string? ReplacedByTokenHash { get; set; }

    public bool IsActive(DateTime nowUtc) => RevokedAtUtc is null && nowUtc < ExpiresAtUtc;
}
