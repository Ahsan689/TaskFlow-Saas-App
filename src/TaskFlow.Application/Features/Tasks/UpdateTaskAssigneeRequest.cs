namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Assigns a task to a tenant member, or unassigns it. The task and its project are
/// identified by the route; only the assignee is in the body.
///
/// <para>
/// <see cref="AssigneeUserId"/> is <c>null</c> to unassign. A non-null value must be
/// a member of the current tenant — the service enforces this, which also keeps the
/// assignment tenant-isolated (a user from another tenant can never be assigned).
/// </para>
/// </summary>
public sealed record UpdateTaskAssigneeRequest(Guid? AssigneeUserId);
