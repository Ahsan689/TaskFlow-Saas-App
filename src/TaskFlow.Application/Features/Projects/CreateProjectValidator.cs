using FluentValidation;

namespace TaskFlow.Application.Features.Projects;

/// <summary>
/// Validates <see cref="CreateProjectRequest"/> at the API boundary. These are
/// input-shape rules (presence, length) that produce a clean 400 with field-level
/// errors before any work happens. Deeper business rules — e.g. the plan's project
/// limit — are enforced in <c>ProjectService</c>, not here, because they need
/// database state.
/// </summary>
public sealed class CreateProjectValidator : AbstractValidator<CreateProjectRequest>
{
    // Keep in step with the EF Core column lengths configured in AppDbContext.
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 2000;

    public CreateProjectValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Project name is required.")
            .MaximumLength(MaxNameLength);

        RuleFor(x => x.Description)
            .MaximumLength(MaxDescriptionLength)
            .When(x => x.Description is not null);
    }
}
