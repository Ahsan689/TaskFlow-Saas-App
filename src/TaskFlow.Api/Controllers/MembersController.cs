using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Constants;
using TaskFlow.Application.Features.Members;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Members of the current tenant. Every action is tenant-scoped automatically: the
/// service reads/writes through the EF Core global query filter, which uses the
/// <c>tenant_id</c> claim via <c>ITenantContext</c>. No action accepts a
/// <c>TenantId</c> from the caller.
///
/// <para>
/// Listing requires any role (Viewer+); adding, changing a role, and removing
/// require Admin+ — enforced with authorization policies, not role-string checks. A
/// member who belongs to another tenant is invisible here, so acting on one returns
/// <b>404, not 403</b> (multi-tenancy rule 5). The Owner cannot be changed or
/// removed through this controller, and a caller cannot act on their own membership.
/// </para>
/// </summary>
[ApiController]
[Route("api/members")]
[Authorize(Policy = ApiPolicies.RequireViewer)]
public sealed class MembersController : ControllerBase
{
    private readonly IMemberService _members;
    private readonly IValidator<AddMemberRequest> _addValidator;
    private readonly IValidator<UpdateMemberRoleRequest> _roleValidator;

    public MembersController(
        IMemberService members,
        IValidator<AddMemberRequest> addValidator,
        IValidator<UpdateMemberRoleRequest> roleValidator)
    {
        _members = members;
        _addValidator = addValidator;
        _roleValidator = roleValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MemberDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await _members.ListAsync(cancellationToken));

    [HttpPost]
    [Authorize(Policy = ApiPolicies.RequireAdmin)]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add(AddMemberRequest request, CancellationToken cancellationToken)
    {
        var validation = await _addValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return InvalidRequest(validation);
        }

        // The service enforces the tenant's plan limit; exceeding it throws a
        // DomainException that the global handler turns into a 400.
        var result = await _members.AddAsync(request, cancellationToken);
        if (result.Succeeded)
        {
            return CreatedAtAction(nameof(List), result.Member);
        }

        return result.Error switch
        {
            MemberError.EmailInUse =>
                Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "That email address is already registered."),
            MemberError.WeakPassword =>
                Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: "Password does not meet requirements.",
                    detail: string.Join(" ", result.Messages)),
            _ => Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: "The request could not be completed.")
        };
    }

    [HttpPut("{userId:guid}/role")]
    [Authorize(Policy = ApiPolicies.RequireAdmin)]
    [ProducesResponseType(typeof(MemberDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeRole(
        Guid userId,
        UpdateMemberRoleRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await _roleValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return InvalidRequest(validation);
        }

        // Owner/self guards in the service throw a DomainException (→ 400); a member
        // of another tenant is not found (→ 404).
        var updated = await _members.ChangeRoleAsync(userId, request, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{userId:guid}")]
    [Authorize(Policy = ApiPolicies.RequireAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid userId, CancellationToken cancellationToken)
    {
        var removed = await _members.RemoveAsync(userId, cancellationToken);
        return removed ? NoContent() : NotFound();
    }

    /// <summary>Maps FluentValidation failures to an RFC 7807 validation problem (400).</summary>
    private IActionResult InvalidRequest(FluentValidation.Results.ValidationResult validation)
    {
        foreach (var error in validation.Errors)
        {
            ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
        }

        return ValidationProblem(ModelState);
    }
}
