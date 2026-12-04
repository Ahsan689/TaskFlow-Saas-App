using TaskFlow.Domain.Common;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;

namespace TaskFlow.Domain.Entities;

/// <summary>
/// An organization: the root of the tenancy model. A Tenant is NOT itself
/// tenant-owned — it does not implement <see cref="ITenantEntity"/>, because it
/// <em>is</em> the tenant. Users, projects, and tasks all belong to one Tenant.
/// </summary>
public class Tenant : Entity, IAuditableEntity
{
    public string Name { get; private set; } = null!;
    public PlanType Plan { get; private set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    // Required by EF Core for materialization.
    private Tenant()
    {
    }

    public Tenant(string name, PlanType plan = PlanType.Free)
    {
        Rename(name);
        Plan = plan;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Tenant name is required.");
        }

        Name = name.Trim();
    }

    /// <summary>
    /// Changes the plan. In normal operation this is only called from a verified
    /// Stripe webhook handler — the database is the source of truth for the plan.
    /// </summary>
    public void ChangePlan(PlanType plan) => Plan = plan;
}
