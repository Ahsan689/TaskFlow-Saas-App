namespace TaskFlow.Application.Features.Projects;

/// <summary>
/// Input to create a project. Deliberately carries no <c>TenantId</c>: the tenant
/// comes only from the authenticated token (see the multi-tenancy rules), never
/// from the request body.
/// </summary>
public sealed record CreateProjectRequest(string Name, string? Description);
