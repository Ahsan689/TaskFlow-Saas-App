using FluentValidation;

namespace TaskFlow.Application.Features.Projects;

/// <summary>
/// Validates <see cref="UpdateProjectRequest"/>. Same input-shape rules as creating
/// a project (presence and length), kept in step with the EF Core column lengths.
/// </summary>
public sealed class UpdateProjectValidator : AbstractValidator<UpdateProjectRequest>
{
    public UpdateProjectValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Project name is required.")
            .MaximumLength(CreateProjectValidator.MaxNameLength);

        RuleFor(x => x.Description)
            .MaximumLength(CreateProjectValidator.MaxDescriptionLength)
            .When(x => x.Description is not null);
    }
}
