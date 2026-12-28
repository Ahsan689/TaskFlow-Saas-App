using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Features.Members;

/// <summary>
/// Adds a new member to the current tenant. Because there is no email-invite
/// infrastructure yet, an admin creates the user directly: they supply the initial
/// credentials and role, then share them with the person out of band.
///
/// <para>
/// No <c>TenantId</c> is accepted — the member is always added to the caller's own
/// tenant, taken from the token. <see cref="Role"/> is restricted to
/// Viewer/Member/Admin by the validator; <c>Owner</c> cannot be granted through
/// member management (see <c>MemberService</c>).
/// </para>
/// </summary>
public sealed record AddMemberRequest(
    string Email,
    string Password,
    string? DisplayName,
    TenantRole Role);

/// <summary>
/// Changes an existing member's role. The target member is identified by the route
/// (their user id), never by this body. <see cref="Role"/> is restricted to
/// Viewer/Member/Admin by the validator.
/// </summary>
public sealed record UpdateMemberRoleRequest(TenantRole Role);
