namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Input to set or clear a task's due date. A <c>null</c> <see cref="DueDate"/>
/// clears it. Like the other task requests it carries no tenant or project id —
/// those come from the route and the token, never the body.
/// </summary>
public sealed record UpdateTaskDueDateRequest(DateOnly? DueDate);
