using FluentValidation;

namespace TaskFlow.Application.Features.Auth;

/// <summary>
/// Boundary rules for registration. The password's minimum length is also enforced
/// by ASP.NET Identity; validating here gives a clean 400 with field errors first.
/// </summary>
public sealed class RegisterValidator : AbstractValidator<RegisterRequest>
{
    public const int MinPasswordLength = 8;
    public const int MaxOrganizationNameLength = 200;

    public RegisterValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress();

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(MinPasswordLength);

        RuleFor(x => x.OrganizationName)
            .NotEmpty()
            .MaximumLength(MaxOrganizationNameLength);
    }
}

/// <summary>Boundary rules for login (presence only; the service verifies them).</summary>
public sealed class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}
