using System.Security.Claims;
using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.Api.Tenancy;

/// <summary>
/// Resolves the current tenant and user from the authenticated request's claims.
/// This is the only place the current <c>TenantId</c> originates — never from
/// request bodies, query strings, or routes.
///
/// <para>
/// Until authentication is wired up, there are no claims, so both properties
/// return <c>null</c> (an anonymous, non-tenant-scoped request).
/// </para>
/// </summary>
public sealed class HttpTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpTenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? TenantId => ReadGuidClaim(TaskFlowClaimTypes.TenantId);

    public Guid? UserId => ReadGuidClaim(ClaimTypes.NameIdentifier);

    private Guid? ReadGuidClaim(string claimType)
    {
        var value = _httpContextAccessor.HttpContext?.User.FindFirst(claimType)?.Value;
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
