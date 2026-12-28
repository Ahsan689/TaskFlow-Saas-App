using FluentValidation;

namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Validates <see cref="UpdateTaskRequest"/>. Same input-shape rules as creating a
/// task (presence and length), kept in step with the EF Core column lengths.
/// </summary>
public sealed class UpdateTaskValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Task title is required.")
            .MaximumLength(CreateTaskValidator.MaxTitleLength);

        RuleFor(x => x.Description)
            .MaximumLength(CreateTaskValidator.MaxDescriptionLength)
            .When(x => x.Description is not null);
    }
}
