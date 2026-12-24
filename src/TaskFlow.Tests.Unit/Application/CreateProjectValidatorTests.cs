using TaskFlow.Application.Features.Projects;
using Xunit;

namespace TaskFlow.Tests.Unit.Application;

/// <summary>
/// Input-shape rules for creating a project. These are the boundary checks that
/// turn into a 400 with field errors before the service runs.
/// </summary>
public class CreateProjectValidatorTests
{
    private readonly CreateProjectValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithBlankName_Fails(string name)
    {
        var result = _validator.Validate(new CreateProjectRequest(name, null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProjectRequest.Name));
    }

    [Fact]
    public void Validate_WithNameTooLong_Fails()
    {
        var name = new string('x', CreateProjectValidator.MaxNameLength + 1);

        var result = _validator.Validate(new CreateProjectRequest(name, null));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_WithDescriptionTooLong_Fails()
    {
        var description = new string('x', CreateProjectValidator.MaxDescriptionLength + 1);

        var result = _validator.Validate(new CreateProjectRequest("Valid", description));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_WithValidRequestAndNullDescription_Passes()
    {
        var result = _validator.Validate(new CreateProjectRequest("Website", null));

        Assert.True(result.IsValid);
    }
}
