using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Constants;
using TaskFlow.Application.Features.Projects;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Projects for the current tenant. Every action is tenant-scoped automatically:
/// the service reads/writes through the EF Core global query filter, which uses
/// the <c>tenant_id</c> claim via <c>ITenantContext</c>. No action accepts a
/// <c>TenantId</c> from the caller.
///
/// <para>
/// Reading requires any role (Viewer+); creating requires Member+ — enforced with
/// authorization policies, not role-string checks. A project that belongs to
/// another tenant is invisible here, so <c>GET /{id}</c> returns <b>404, not
/// 403</b> — it never reveals whether the id exists (multi-tenancy rule 5).
/// </para>
/// </summary>
[ApiController]
[Route("api/projects")]
[Authorize(Policy = ApiPolicies.RequireViewer)]
public sealed class ProjectsController : ControllerBase
{
    private readonly IProjectService _projects;
    private readonly IValidator<CreateProjectRequest> _createValidator;
    private readonly IValidator<UpdateProjectRequest> _updateValidator;

    public ProjectsController(
        IProjectService projects,
        IValidator<CreateProjectRequest> createValidator,
        IValidator<UpdateProjectRequest> updateValidator)
    {
        _projects = projects;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProjectDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await _projects.ListAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var project = await _projects.GetAsync(id, cancellationToken);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpPost]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateProjectRequest request, CancellationToken cancellationToken)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            foreach (var error in validation.Errors)
            {
                ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        // The service enforces the tenant's plan limit; exceeding it throws a
        // DomainException that the global handler turns into a 400.
        var created = await _projects.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateProjectRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            foreach (var error in validation.Errors)
            {
                ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        var updated = await _projects.UpdateAsync(id, request, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    // Deleting a project also deletes its tasks (database cascade), so it requires a
    // higher role than creating or editing.
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = ApiPolicies.RequireAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await _projects.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
