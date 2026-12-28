namespace TaskFlow.Application.Features.Projects;

/// <summary>
/// Input to edit a project's name and description. Like <see cref="CreateProjectRequest"/>
/// it carries no <c>TenantId</c> — the tenant comes only from the token.
/// </summary>
public sealed record UpdateProjectRequest(string Name, string? Description);
