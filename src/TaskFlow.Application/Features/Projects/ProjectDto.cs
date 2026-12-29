using TaskFlow.Domain.Entities;

namespace TaskFlow.Application.Features.Projects;

/// <summary>
/// The shape of a project as the API returns it. A DTO (not the EF entity) is
/// exposed at the boundary, so persistence concerns and the entity's private
/// setters never leak to clients. <c>TenantId</c> is intentionally omitted — it
/// is implied by the caller's token and is not the client's business.
/// </summary>
public sealed record ProjectDto(
    Guid Id,
    string Name,
    string? Description,
    string Status,
    int TaskCount,
    int DoneCount,
    int OverdueCount,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static ProjectDto FromEntity(Project project, ProjectTaskCounts counts) => new(
        project.Id,
        project.Name,
        project.Description,
        project.Status.ToString(),
        counts.Total,
        counts.Done,
        counts.Overdue,
        project.CreatedAtUtc,
        project.UpdatedAtUtc);

    /// <summary>For a project with no tasks yet (e.g. just created): all counts zero.</summary>
    public static ProjectDto FromEntity(Project project) =>
        FromEntity(project, ProjectTaskCounts.Empty);
}
