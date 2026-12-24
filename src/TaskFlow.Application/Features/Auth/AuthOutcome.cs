namespace TaskFlow.Application.Features.Auth;

/// <summary>
/// Why an auth operation failed. Auth failures are not domain-rule violations
/// (which map to 400), so they are returned as a result the controller maps to the
/// right HTTP status (401 for bad credentials, 423/403 for lockout, 409 for a
/// taken email, etc.) rather than thrown.
/// </summary>
public enum AuthError
{
    None = 0,
    InvalidCredentials,
    LockedOut,
    EmailInUse,
    WeakPassword,
    InvalidRefreshToken,
    NoTenant
}

/// <summary>
/// The result of an auth operation: either success with <see cref="Tokens"/>, or a
/// failure with an <see cref="Error"/> and optional human-readable messages.
/// </summary>
public sealed record AuthOutcome
{
    public AuthResult? Tokens { get; init; }
    public AuthError Error { get; init; }
    public IReadOnlyList<string> Messages { get; init; } = Array.Empty<string>();

    public bool Succeeded => Error == AuthError.None && Tokens is not null;

    public static AuthOutcome Success(AuthResult tokens) =>
        new() { Tokens = tokens, Error = AuthError.None };

    public static AuthOutcome Fail(AuthError error, params string[] messages) =>
        new() { Error = error, Messages = messages };
}
