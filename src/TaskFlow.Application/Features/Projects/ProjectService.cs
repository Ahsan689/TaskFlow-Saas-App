using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using TaskFlow.Domain.Plans;

namespace TaskFlow.Application.Features.Projects;

/// <inheritdoc cref="IProjectService"/>
public sealed class ProjectService : IProjectService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public ProjectService(IAppDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    /// <summary>
    /// Today as a calendar day, for the overdue comparison. Uses UTC — the server has
    /// no single user time zone — which may differ from a viewer's local day by at most
    /// one day at the boundary; acceptable for a roll-up count.
    /// </summary>
    private DateOnly Today() => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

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

        // One grouped query for every project's task roll-up (avoids an N+1). The task
        // query is tenant-filtered, so these counts cover the current tenant only.
        var today = Today();
        var stats = await _db.Tasks
            .GroupBy(t => t.ProjectId)
            .Select(g => new
            {
                ProjectId = g.Key,
                Total = g.Count(),
                Done = g.Count(t => t.Status == TaskItemStatus.Done),
                Overdue = g.Count(t =>
                    t.DueDate != null && t.DueDate < today && t.Status != TaskItemStatus.Done),
            })
            .ToListAsync(cancellationToken);

        var byProject = stats.ToDictionary(s => s.ProjectId);

        return projects
            .Select(p => ProjectDto.FromEntity(
                p,
                byProject.TryGetValue(p.Id, out var s)
                    ? new ProjectTaskCounts(s.Total, s.Done, s.Overdue)
                    : ProjectTaskCounts.Empty))
            .ToList();
    }

    public async Task<ProjectDto?> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return project is null ? null : ProjectDto.FromEntity(project, await CountsForAsync(id, cancellationToken));
    }

    public async Task<ProjectDto?> UpdateAsync(
        Guid id,
        UpdateProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        // Query-filtered to the current tenant: a project owned by another tenant
        // is not found, and the API returns 404.
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (project is null)
        {
            return null;
        }

        // The entity validates its own name; a blank name throws DomainException.
        project.Rename(request.Name);
        project.UpdateDescription(request.Description);
        await _db.SaveChangesAsync(cancellationToken);

        return ProjectDto.FromEntity(project, await CountsForAsync(id, cancellationToken));
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (project is null)
        {
            return false;
        }

        // The project's tasks are removed by the database FK cascade (configured in
        // AppDbContext), so we do not need to load and delete them here.
        _db.Projects.Remove(project);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Task roll-up for a single project. The task query is tenant-filtered, so it
    /// counts only the current tenant's tasks under that project.
    /// </summary>
    private async Task<ProjectTaskCounts> CountsForAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var today = Today();
        var counts = await _db.Tasks
            .Where(t => t.ProjectId == projectId)
            .GroupBy(_ => 1)
            .Select(g => new ProjectTaskCounts(
                g.Count(),
                g.Count(t => t.Status == TaskItemStatus.Done),
                g.Count(t =>
                    t.DueDate != null && t.DueDate < today && t.Status != TaskItemStatus.Done)))
            .FirstOrDefaultAsync(cancellationToken);

        return counts ?? ProjectTaskCounts.Empty;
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
