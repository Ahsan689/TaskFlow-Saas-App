using TaskFlow.Domain.Entities;

namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// The shape of a task as the API returns it. A DTO (not the EF entity) is exposed
/// at the boundary. <c>TenantId</c> is intentionally omitted — it is implied by the
/// caller's token and is never the client's business.
/// </summary>
public sealed record TaskDto(
    Guid Id,
    Guid ProjectId,
    string Title,
    string? Description,
    string Status,
    Guid? AssigneeUserId,
    DateOnly? DueDate,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static TaskDto FromEntity(TaskItem task) => new(
        task.Id,
        task.ProjectId,
        task.Title,
        task.Description,
        task.Status.ToString(),
        task.AssigneeUserId,
        task.DueDate,
        task.CreatedAtUtc,
        task.UpdatedAtUtc);
}
