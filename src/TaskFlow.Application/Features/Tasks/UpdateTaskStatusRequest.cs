using TaskFlow.Domain.Enums;

namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Moves a task to a new workflow state (Todo / InProgress / Done). The task and
/// its project are identified by the route; only the target status is in the body.
/// </summary>
public sealed record UpdateTaskStatusRequest(TaskItemStatus Status);
