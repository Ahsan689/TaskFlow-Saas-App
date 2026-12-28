namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Input to edit a task's title and description. Like <see cref="CreateTaskRequest"/>
/// it carries no tenant or project id — those come from the route and the token.
/// </summary>
public sealed record UpdateTaskRequest(string Title, string? Description);
