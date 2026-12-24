using FluentValidation;

namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Validates <see cref="UpdateTaskStatusRequest"/>. Guards against an out-of-range
/// status value (e.g. a client posting an integer the enum does not define), which
/// would otherwise move a task to a meaningless state.
/// </summary>
public sealed class UpdateTaskStatusValidator : AbstractValidator<UpdateTaskStatusRequest>
{
    public UpdateTaskStatusValidator()
    {
        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Unknown task status.");
    }
}
