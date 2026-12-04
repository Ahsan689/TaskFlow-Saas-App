using TaskFlow.Domain.Common;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;

namespace TaskFlow.Domain.Entities;

/// <summary>
/// A single task, belonging to a project. Tenant-owned.
///
/// <para>
/// <see cref="TenantId"/> is denormalized onto the task even though its parent
/// project already carries one. This lets the EF global query filter scope tasks
/// to the current tenant directly (no join), and is defense-in-depth for the
/// tenant-isolation rule: a task can never be read without the filter matching.
/// </para>
/// </summary>
public class TaskItem : Entity, ITenantEntity, IAuditableEntity
{
    public Guid TenantId { get; set; }

    public Guid ProjectId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public TaskItemStatus Status { get; private set; }
    public Guid? AssigneeUserId { get; private set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    private TaskItem()
    {
    }

    public TaskItem(Guid projectId, string title, string? description = null)
    {
        if (projectId == Guid.Empty)
        {
            throw new DomainException("ProjectId is required for a task.");
        }

        ProjectId = projectId;
        Rename(title);
        Description = Normalize(description);
        Status = TaskItemStatus.Todo;
    }

    public void Rename(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Task title is required.");
        }

        Title = title.Trim();
    }

    public void UpdateDescription(string? description) => Description = Normalize(description);

    public void MoveTo(TaskItemStatus status) => Status = status;

    public void AssignTo(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("Assignee UserId is required.");
        }

        AssigneeUserId = userId;
    }

    public void Unassign() => AssigneeUserId = null;

    private static string? Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
