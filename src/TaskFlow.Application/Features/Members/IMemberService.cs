namespace TaskFlow.Application.Features.Members;

/// <summary>
/// Manages the members of the <b>current</b> tenant: who belongs to it and with
/// what role. Every operation is scoped to the caller's tenant (from the token);
/// no method accepts a tenant id. A member of another tenant is simply not found,
/// so the API returns 404 rather than revealing that they exist.
///
/// <para>
/// The implementation lives in Infrastructure because it orchestrates ASP.NET
/// Identity (<c>UserManager</c>) to create users and read their email/display name.
/// </para>
/// </summary>
public interface IMemberService
{
    /// <summary>Lists the current tenant's members, ordered by email.</summary>
    Task<IReadOnlyList<MemberDto>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new user and adds them to the current tenant with the requested
    /// role. Enforces the plan's user limit. Returns a failure result for a
    /// duplicate email or a password Identity rejects.
    /// </summary>
    Task<AddMemberResult> AddAsync(AddMemberRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes a member's role. Returns <c>null</c> if no such member exists in the
    /// current tenant (→ 404). The Owner's role cannot be changed, and callers
    /// cannot change their own role — both throw a <c>DomainException</c> (→ 400).
    /// </summary>
    Task<MemberDto?> ChangeRoleAsync(
        Guid userId,
        UpdateMemberRoleRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a member from the current tenant (the membership link only; the user
    /// account is left intact, since a user may belong to other tenants). Returns
    /// <c>false</c> if no such member exists here (→ 404). The Owner cannot be
    /// removed, and callers cannot remove themselves — both throw a
    /// <c>DomainException</c> (→ 400).
    /// </summary>
    Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default);
}
