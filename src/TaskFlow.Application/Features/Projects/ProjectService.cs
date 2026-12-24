using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Exceptions;
using TaskFlow.Domain.Plans;

namespace TaskFlow.Application.Features.Projects;

/// <inheritdoc cref="IProjectService"/>
public sealed class ProjectService : IProjectService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenant;

    public ProjectService(IAppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<ProjectDto> CreateAsync(
        CreateProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var tenant = await LoadCurrentTenantAsync(cancellationToken);

        // Enforce the plan's project limit in the Application layer (never only in
        // the UI). The count runs through the global query filter, so it is the
        // current tenant's projects only.
        var max = PlanLimits.MaxProjects(tenant.Plan);
        var existing = await _db.Projects.CountAsync(cancellationToken);
        if (existing >= max)
        {
            throw new DomainException(
                $"Your current plan allows at most {max} projects. Upgrade to add more.");
        }

        // The entity validates its own name; TenantId is stamped by the save
        // interceptor from the token, so we never set it here.
        var project = new Project(request.Name, request.Description);
        _db.Projects.Add(project);
        await _db.SaveChangesAsync(cancellationToken);

        return ProjectDto.FromEntity(project);
    }

    public async Task<IReadOnlyList<ProjectDto>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var projects = await _db.Projects
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return projects.Select(ProjectDto.FromEntity).ToList();
    }

    public async Task<ProjectDto?> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return project is null ? null : ProjectDto.FromEntity(project);
    }

    /// <summary>
    /// Loads the current tenant (not query-filtered, since a tenant is not
    /// tenant-owned). Fails closed if there is no authenticated tenant — a
    /// tenant-scoped operation must never run without one.
    /// </summary>
    private async Task<Tenant> LoadCurrentTenantAsync(CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId
            ?? throw new InvalidOperationException(
                "A tenant-scoped operation was attempted without an authenticated tenant.");

        return await _db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The current tenant '{tenantId}' no longer exists.");
    }
}
