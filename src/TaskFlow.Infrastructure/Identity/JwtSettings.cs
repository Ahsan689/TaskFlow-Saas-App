namespace TaskFlow.Infrastructure.Identity;

/// <summary>
/// JWT configuration, bound from the <c>Jwt</c> configuration section.
///
/// <para>
/// <see cref="SigningKey"/> is a secret: it comes from user-secrets (dev) or an
/// environment variable (prod) and must never be committed. It must be at least
/// 32 bytes (256 bits) for HMAC-SHA256; <c>TokenService</c> enforces this.
/// </para>
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}
