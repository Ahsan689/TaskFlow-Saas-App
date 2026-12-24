namespace TaskFlow.Application.Features.Auth;

/// <summary>
/// Signs a brand-new user up and creates their organization in one step. The
/// caller becomes the <c>Owner</c> of the new tenant. No <c>TenantId</c> is
/// supplied — it does not exist yet.
/// </summary>
public sealed record RegisterRequest(
    string Email,
    string Password,
    string OrganizationName,
    string? DisplayName);

/// <summary>Credentials for an existing user.</summary>
public sealed record LoginRequest(string Email, string Password);

/// <summary>Carries a raw refresh token (used by the refresh and logout endpoints).</summary>
public sealed record RefreshRequest(string RefreshToken);

/// <summary>
/// The tokens returned on a successful register/login/refresh. The access token is
/// a JWT; the refresh token is the raw opaque value (store it client-side, send it
/// back to refresh). Only the server keeps a hash of the refresh token.
/// </summary>
public sealed record AuthResult(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken);
