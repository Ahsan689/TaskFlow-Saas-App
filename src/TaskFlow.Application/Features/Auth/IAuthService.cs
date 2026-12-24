namespace TaskFlow.Application.Features.Auth;

/// <summary>
/// The authentication workflow: sign up, sign in, rotate tokens, and sign out.
/// Returns <see cref="AuthOutcome"/> rather than throwing for expected failures
/// (bad credentials, lockout, taken email), so the API maps them to the right
/// status without leaking which part failed.
/// </summary>
public interface IAuthService
{
    /// <summary>Creates a user and their organization; the user becomes its Owner.</summary>
    Task<AuthOutcome> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    /// <summary>Verifies credentials and issues tokens scoped to the user's tenant.</summary>
    Task<AuthOutcome> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges a valid refresh token for a new access + refresh pair, rotating
    /// (revoking) the old refresh token. Reuse of an already-rotated token is
    /// treated as possible theft and revokes the user's active tokens.
    /// </summary>
    Task<AuthOutcome> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Revokes the given refresh token. Idempotent.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);
}
