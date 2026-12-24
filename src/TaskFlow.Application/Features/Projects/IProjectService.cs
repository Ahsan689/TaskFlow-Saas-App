namespace TaskFlow.Application.Features.Projects;

/// <summary>
/// Business operations for projects. All operations are implicitly scoped to the
/// current tenant (the EF Core global query filter and the save interceptor do
/// this), so callers never pass a <c>TenantId</c>. This interface is what the
/// future AI agent (Phase 2) will call as a tool, under the same tenant and
/// permission checks as a normal user.
/// </summary>
public interface IProjectService
{
    /// <summary>
    /// Creates a project for the current tenant, after enforcing the tenant's
    /// plan limit. Throws <c>DomainException</c> if the limit is reached or the
    /// name is invalid.
    /// </summary>
    Task<ProjectDto> CreateAsync(CreateProjectRequest request, CancellationToken cancellationToken = default);

    /// <summary>Lists the current tenant's projects, ordered by name.</summary>
    Task<IReadOnlyList<ProjectDto>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a single project by id, or <c>null</c> if it does not exist for the
    /// current tenant. A project owned by another tenant is invisible here (the
    /// query filter hides it), so the caller returns 404 — not 403 — which avoids
    /// leaking whether the id exists.
    /// </summary>
    Task<ProjectDto?> GetAsync(Guid id, CancellationToken cancellationToken = default);
}
