namespace TaskFlow.Domain.Common;

/// <summary>
/// Marks an entity as belonging to a single tenant (organization).
///
/// Multi-tenancy rules (see CLAUDE.md):
///  - Every tenant-owned entity implements this interface and has a
///    non-nullable <see cref="TenantId"/>.
///  - <see cref="TenantId"/> is set automatically on save from the authenticated
///    user's token claim — never from request input — and cannot be changed
///    afterwards.
///  - EF Core global query filters use this interface to scope every query to
///    the current tenant.
///
/// The setter is public so the persistence layer's SaveChanges interceptor can
/// assign it; application code must never set it from request data.
/// </summary>
public interface ITenantEntity
{
    Guid TenantId { get; set; }
}
