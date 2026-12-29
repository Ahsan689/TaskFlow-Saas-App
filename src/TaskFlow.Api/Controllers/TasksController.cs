using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Constants;
using TaskFlow.Application.Features.Tasks;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Tasks within a project. The project id is in the route; the tenant is always
/// taken from the <c>tenant_id</c> claim via <c>ITenantContext</c> and the EF Core
/// global query filter. No action accepts a <c>TenantId</c> from the caller.
///
/// <para>
/// Reading requires any role (Viewer+); creating and changing status require
/// Member+ — enforced with authorization policies, not role-string checks. A
/// project or task that belongs to another tenant is invisible here, so those
/// actions return <b>404, not 403</b> — they never reveal whether the id exists
/// (multi-tenancy rule 5).
/// </para>
/// </summary>
[ApiController]
[Route("api/projects/{projectId:guid}/tasks")]
[Authorize(Policy = ApiPolicies.RequireViewer)]
public sealed class TasksController : ControllerBase
{
    private readonly ITaskService _tasks;
    private readonly IValidator<CreateTaskRequest> _createValidator;
    private readonly IValidator<UpdateTaskRequest> _updateValidator;
    private readonly IValidator<UpdateTaskStatusRequest> _statusValidator;

    public TasksController(
        ITaskService tasks,
        IValidator<CreateTaskRequest> createValidator,
        IValidator<UpdateTaskRequest> updateValidator,
        IValidator<UpdateTaskStatusRequest> statusValidator)
    {
        _tasks = tasks;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _statusValidator = statusValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TaskDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(Guid projectId, CancellationToken cancellationToken)
    {
        var tasks = await _tasks.ListAsync(projectId, cancellationToken);
        return tasks is null ? NotFound() : Ok(tasks);
    }

    [HttpPost]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(typeof(TaskDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(
        Guid projectId,
        CreateTaskRequest request,
        CancellationToken cancellationToken)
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

        var created = await _tasks.CreateAsync(projectId, request, cancellationToken);

        // Null means the project does not exist for this tenant: 404, not 403.
        return created is null
            ? NotFound()
            : CreatedAtAction(nameof(List), new { projectId }, created);
    }

    [HttpPatch("{taskId:guid}/status")]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(typeof(TaskDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(
        Guid projectId,
        Guid taskId,
        UpdateTaskStatusRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await _statusValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            foreach (var error in validation.Errors)
            {
                ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        var updated = await _tasks.UpdateStatusAsync(projectId, taskId, request.Status, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpPut("{taskId:guid}")]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(typeof(TaskDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid projectId,
        Guid taskId,
        UpdateTaskRequest request,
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

        var updated = await _tasks.UpdateAsync(projectId, taskId, request, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    // Assign the task to a tenant member, or unassign it (null assignee). The assignee
    // must belong to the current tenant; the service rejects anyone else with a
    // DomainException the global handler turns into a 400.
    [HttpPatch("{taskId:guid}/assignee")]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(typeof(TaskDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAssignee(
        Guid projectId,
        Guid taskId,
        UpdateTaskAssigneeRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _tasks.UpdateAssigneeAsync(
            projectId, taskId, request.AssigneeUserId, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    // Set or clear (null due date) the day a task is due. No boundary validator: a
    // nullable date needs no shape rules, and a past date is valid (overdue tasks).
    [HttpPatch("{taskId:guid}/due-date")]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(typeof(TaskDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateDueDate(
        Guid projectId,
        Guid taskId,
        UpdateTaskDueDateRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _tasks.UpdateDueDateAsync(
            projectId, taskId, request.DueDate, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{taskId:guid}")]
    [Authorize(Policy = ApiPolicies.RequireMember)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid projectId, Guid taskId, CancellationToken cancellationToken)
    {
        var deleted = await _tasks.DeleteAsync(projectId, taskId, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
