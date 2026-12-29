using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Business operations for tasks, always scoped to a project within the current
/// tenant. The EF Core global query filter and the save interceptor enforce tenant
/// isolation, so callers never pass a <c>TenantId</c>.
///
/// <para>
/// A project that belongs to another tenant is invisible here, so these methods
/// return <c>null</c> rather than throwing when the project (or task) is not found
/// for the current tenant. The API turns that into a 404 — not a 403 — which avoids
/// leaking whether the id exists (multi-tenancy rule 5). This is also the surface
/// the Phase-2 AI agent will call as a tool, under the same checks as a user.
/// </para>
/// </summary>
public interface ITaskService
{
    /// <summary>
    /// Lists the tasks of a project, newest first, or <c>null</c> if the project
    /// does not exist for the current tenant.
    /// </summary>
    Task<IReadOnlyList<TaskDto>?> ListAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a task under a project, or returns <c>null</c> if the project does
    /// not exist for the current tenant. Throws <c>DomainException</c> if the title
    /// is invalid.
    /// </summary>
    Task<TaskDto?> CreateAsync(Guid projectId, CreateTaskRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves a task to a new status, or returns <c>null</c> if the task does not
    /// exist for the current tenant under that project.
    /// </summary>
    Task<TaskDto?> UpdateStatusAsync(Guid projectId, Guid taskId, TaskItemStatus status, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates a task's title and description, or returns <c>null</c> if the task
    /// does not exist for the current tenant under that project. Throws
    /// <c>DomainException</c> if the title is invalid.
    /// </summary>
    Task<TaskDto?> UpdateAsync(Guid projectId, Guid taskId, UpdateTaskRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Assigns a task to a tenant member, or unassigns it when
    /// <paramref name="assigneeUserId"/> is <c>null</c>. Returns <c>null</c> if the
    /// task does not exist for the current tenant under that project. Throws
    /// <c>DomainException</c> if a non-null assignee is not a member of the current
    /// tenant — which also prevents assigning a user from another tenant.
    /// </summary>
    Task<TaskDto?> UpdateAssigneeAsync(Guid projectId, Guid taskId, Guid? assigneeUserId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets or clears (with a <c>null</c> <paramref name="dueDate"/>) a task's due
    /// date, or returns <c>null</c> if the task does not exist for the current tenant
    /// under that project.
    /// </summary>
    Task<TaskDto?> UpdateDueDateAsync(Guid projectId, Guid taskId, DateOnly? dueDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a task. Returns <c>true</c> if it was deleted, or <c>false</c> if it
    /// does not exist for the current tenant under that project (the API returns
    /// 404, not 403).
    /// </summary>
    Task<bool> DeleteAsync(Guid projectId, Guid taskId, CancellationToken cancellationToken = default);
}
