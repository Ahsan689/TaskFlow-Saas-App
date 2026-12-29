namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Input to create a task. Carries no <c>TenantId</c> and no <c>ProjectId</c>: the
/// tenant comes only from the token, and the project comes from the route, never
/// from the request body (see the multi-tenancy rules).
/// </summary>
public sealed record CreateTaskRequest(string Title, string? Description, DateOnly? DueDate = null);
