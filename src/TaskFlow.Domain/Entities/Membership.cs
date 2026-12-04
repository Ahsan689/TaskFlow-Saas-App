using TaskFlow.Domain.Common;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;

namespace TaskFlow.Domain.Entities;

/// <summary>
/// Links a user to a tenant with a role. A single user can be a member of more
/// than one tenant (one Membership per tenant they belong to).
///
/// <para>
/// <see cref="UserId"/> is a plain <see cref="Guid"/>, not a navigation to the
/// ASP.NET Identity user. The Identity user type lives in the Infrastructure
/// layer; keeping only the id here means the Domain stays free of any Identity
/// dependency. The EF mapping connects the two.
/// </para>
/// </summary>
public class Membership : Entity, ITenantEntity, IAuditableEntity
{
    // Set automatically on save from the current tenant context — never from request input.
    public Guid TenantId { get; set; }

    public Guid UserId { get; private set; }
    public TenantRole Role { get; private set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    private Membership()
    {
    }

    public Membership(Guid userId, TenantRole role)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("UserId is required for a membership.");
        }

        UserId = userId;
        Role = role;
    }

    public void ChangeRole(TenantRole role) => Role = role;
}
