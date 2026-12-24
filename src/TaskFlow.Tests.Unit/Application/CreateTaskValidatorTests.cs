using TaskFlow.Application.Features.Tasks;
using TaskFlow.Domain.Enums;
using Xunit;

namespace TaskFlow.Tests.Unit.Application;

/// <summary>
/// Input-shape rules for creating a task and moving its status. These are the
/// boundary checks that turn into a 400 with field errors before the service runs.
/// </summary>
public class CreateTaskValidatorTests
{
    private readonly CreateTaskValidator _createValidator = new();
    private readonly UpdateTaskStatusValidator _statusValidator = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithBlankTitle_Fails(string title)
    {
        var result = _createValidator.Validate(new CreateTaskRequest(title, null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTaskRequest.Title));
    }

    [Fact]
    public void Validate_WithTitleTooLong_Fails()
    {
        var title = new string('x', CreateTaskValidator.MaxTitleLength + 1);

        var result = _createValidator.Validate(new CreateTaskRequest(title, null));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_WithDescriptionTooLong_Fails()
    {
        var description = new string('x', CreateTaskValidator.MaxDescriptionLength + 1);

        var result = _createValidator.Validate(new CreateTaskRequest("Valid", description));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_WithValidRequestAndNullDescription_Passes()
    {
        var result = _createValidator.Validate(new CreateTaskRequest("Write docs", null));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateStatus_WithKnownStatus_Passes()
    {
        var result = _statusValidator.Validate(new UpdateTaskStatusRequest(TaskItemStatus.InProgress));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateStatus_WithUndefinedEnumValue_Fails()
    {
        var result = _statusValidator.Validate(new UpdateTaskStatusRequest((TaskItemStatus)99));

        Assert.False(result.IsValid);
    }
}
