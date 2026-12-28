using FluentValidation;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Features.Members;

/// <summary>
/// Boundary rules for adding a member. Presence/length/shape only — a clean 400
/// with field errors before any work happens. The plan's user limit and
/// tenant-isolation live in <c>MemberService</c>, because they need database state.
///
/// <para>
/// <see cref="AddMemberRequest.Role"/> must be Viewer, Member, or Admin.
/// <c>Owner</c> is deliberately not grantable through member management, so that a
/// tenant always keeps exactly one Owner and no admin can mint a second one.
/// </para>
/// </summary>
public sealed class AddMemberValidator : AbstractValidator<AddMemberRequest>
{
    // Kept in step with Identity's password policy (see AddInfrastructure).
    public const int MinPasswordLength = 8;
    public const int MaxDisplayNameLength = 200;

    public AddMemberValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress();

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(MinPasswordLength);

        RuleFor(x => x.DisplayName)
            .MaximumLength(MaxDisplayNameLength)
            .When(x => x.DisplayName is not null);

        RuleFor(x => x.Role)
            .Must(MemberRoles.IsAssignable)
            .WithMessage("Role must be Viewer, Member, or Admin.");
    }
}

/// <summary>Boundary rules for changing a member's role (same role restriction as adding).</summary>
public sealed class UpdateMemberRoleValidator : AbstractValidator<UpdateMemberRoleRequest>
{
    public UpdateMemberRoleValidator()
    {
        RuleFor(x => x.Role)
            .Must(MemberRoles.IsAssignable)
            .WithMessage("Role must be Viewer, Member, or Admin.");
    }
}

/// <summary>
/// The roles that member management may assign. <c>Owner</c> is excluded on purpose
/// (see <see cref="AddMemberValidator"/>). Defined once so the validators and the
/// service agree on the rule — the service re-checks it as defense in depth, since a
/// non-HTTP caller (e.g. a future agent) could bypass the boundary validators.
/// </summary>
public static class MemberRoles
{
    public static bool IsAssignable(TenantRole role) =>
        role is TenantRole.Viewer or TenantRole.Member or TenantRole.Admin;
}
