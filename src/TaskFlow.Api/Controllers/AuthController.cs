using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TaskFlow.Api.Constants;
using TaskFlow.Application.Features.Auth;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Authentication endpoints: sign up, sign in, rotate tokens, and sign out.
/// Anonymous (no token required) and rate-limited more strictly than the rest of
/// the API. The controller stays thin: validate input, call the service, map the
/// outcome to a status code.
/// </summary>
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting(ApiPolicies.AuthRateLimit)]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;

    public AuthController(
        IAuthService auth,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator)
    {
        _auth = auth;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var validation = await _registerValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return InvalidRequest(validation);
        }

        var outcome = await _auth.RegisterAsync(request, cancellationToken);
        return ToResponse(outcome);
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var validation = await _loginValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return InvalidRequest(validation);
        }

        var outcome = await _auth.LoginAsync(request, cancellationToken);
        return ToResponse(outcome);
    }

    [HttpPost("refresh")]
    [ProducesResponseType(typeof(AuthResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "A refresh token is required.");
        }

        var outcome = await _auth.RefreshAsync(request.RefreshToken, cancellationToken);
        return ToResponse(outcome);
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken cancellationToken)
    {
        // Idempotent: revoking an unknown/already-revoked token still returns 204.
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            await _auth.LogoutAsync(request.RefreshToken, cancellationToken);
        }

        return NoContent();
    }

    private IActionResult ToResponse(AuthOutcome outcome)
    {
        if (outcome.Succeeded)
        {
            return Ok(outcome.Tokens);
        }

        return outcome.Error switch
        {
            AuthError.InvalidCredentials =>
                Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password."),
            AuthError.InvalidRefreshToken =>
                Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid or expired refresh token."),
            AuthError.LockedOut =>
                Problem(statusCode: StatusCodes.Status423Locked, title: "Account locked.",
                    detail: "Too many failed sign-in attempts. Please try again later."),
            AuthError.EmailInUse =>
                Problem(statusCode: StatusCodes.Status409Conflict, title: "That email address is already registered."),
            AuthError.NoTenant =>
                Problem(statusCode: StatusCodes.Status403Forbidden, title: "This account has no organization."),
            AuthError.WeakPassword =>
                Problem(statusCode: StatusCodes.Status400BadRequest, title: "Password does not meet requirements.",
                    detail: string.Join(" ", outcome.Messages)),
            _ => Problem(statusCode: StatusCodes.Status400BadRequest, title: "The request could not be completed.")
        };
    }

    /// <summary>Maps FluentValidation failures to an RFC 7807 validation problem (400).</summary>
    private IActionResult InvalidRequest(FluentValidation.Results.ValidationResult validation)
    {
        foreach (var error in validation.Errors)
        {
            ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
        }

        return ValidationProblem(ModelState);
    }
}
