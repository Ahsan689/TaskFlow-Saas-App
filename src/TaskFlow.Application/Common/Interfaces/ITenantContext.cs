namespace TaskFlow.Application.Common.Interfaces;

/// <summary>
/// Supplies the current tenant and user, resolved from the authenticated request
/// (the JWT claims). This is the single source of the current <c>TenantId</c> —
/// per the multi-tenancy rules, it must never come from request input.
///
/// <para>
/// Both values are nullable because some requests are not tenant-scoped:
/// anonymous endpoints (login/register), signup (the tenant does not exist yet),
/// and Stripe webhooks (no user at all). Callers that require a tenant should
/// fail closed when it is absent.
/// </para>
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }

    Guid? UserId { get; }
}
