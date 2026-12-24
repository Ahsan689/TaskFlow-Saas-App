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
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static ProjectDto FromEntity(Project project) => new(
        project.Id,
        project.Name,
        project.Description,
        project.Status.ToString(),
        project.CreatedAtUtc,
        project.UpdatedAtUtc);
}
