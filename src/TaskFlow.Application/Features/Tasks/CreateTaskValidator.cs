using FluentValidation;

namespace TaskFlow.Application.Features.Tasks;

/// <summary>
/// Validates <see cref="CreateTaskRequest"/> at the API boundary: input-shape rules
/// (presence, length) that produce a clean 400 with field-level errors before any
/// work happens. The lengths match the EF Core column lengths in AppDbContext.
/// </summary>
public sealed class CreateTaskValidator : AbstractValidator<CreateTaskRequest>
{
    public const int MaxTitleLength = 300;
    public const int MaxDescriptionLength = 4000;

    public CreateTaskValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Task title is required.")
            .MaximumLength(MaxTitleLength);

        RuleFor(x => x.Description)
            .MaximumLength(MaxDescriptionLength)
            .When(x => x.Description is not null);
    }
}
