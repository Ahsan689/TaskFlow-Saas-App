using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using Xunit;

namespace TaskFlow.Tests.Unit.Domain;

public class TaskItemTests
{
    [Fact]
    public void Constructor_WithValidData_StartsTodoAndUnassigned()
    {
        var projectId = Guid.NewGuid();

        var task = new TaskItem(projectId, "  Write tests  ");

        Assert.Equal(projectId, task.ProjectId);
        Assert.Equal("Write tests", task.Title);
        Assert.Equal(TaskItemStatus.Todo, task.Status);
        Assert.Null(task.AssigneeUserId);
        Assert.Null(task.DueDate);
    }

    [Fact]
    public void Constructor_WithDueDate_SetsDueDate()
    {
        var due = new DateOnly(2026, 12, 31);

        var task = new TaskItem(Guid.NewGuid(), "Task", dueDate: due);

        Assert.Equal(due, task.DueDate);
    }

    [Fact]
    public void SetDueDate_WithValue_SetsDueDate()
    {
        var task = new TaskItem(Guid.NewGuid(), "Task");
        var due = new DateOnly(2027, 1, 15);

        task.SetDueDate(due);

        Assert.Equal(due, task.DueDate);
    }

    [Fact]
    public void SetDueDate_WithNull_ClearsDueDate()
    {
        var task = new TaskItem(Guid.NewGuid(), "Task", dueDate: new DateOnly(2027, 1, 1));

        task.SetDueDate(null);

        Assert.Null(task.DueDate);
    }

    [Fact]
    public void Constructor_WithEmptyProjectId_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => new TaskItem(Guid.Empty, "Title"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Constructor_WithBlankTitle_ThrowsDomainException(string? title)
    {
        Assert.Throws<DomainException>(() => new TaskItem(Guid.NewGuid(), title!));
    }

    [Fact]
    public void MoveTo_ChangesStatus()
    {
        var task = new TaskItem(Guid.NewGuid(), "Task");

        task.MoveTo(TaskItemStatus.InProgress);

        Assert.Equal(TaskItemStatus.InProgress, task.Status);
    }

    [Fact]
    public void AssignTo_WithValidUser_SetsAssignee()
    {
        var task = new TaskItem(Guid.NewGuid(), "Task");
        var userId = Guid.NewGuid();

        task.AssignTo(userId);

        Assert.Equal(userId, task.AssigneeUserId);
    }

    [Fact]
    public void AssignTo_WithEmptyUser_ThrowsDomainException()
    {
        var task = new TaskItem(Guid.NewGuid(), "Task");

        Assert.Throws<DomainException>(() => task.AssignTo(Guid.Empty));
    }

    [Fact]
    public void Unassign_AfterAssign_ClearsAssignee()
    {
        var task = new TaskItem(Guid.NewGuid(), "Task");
        task.AssignTo(Guid.NewGuid());

        task.Unassign();

        Assert.Null(task.AssigneeUserId);
    }
}
