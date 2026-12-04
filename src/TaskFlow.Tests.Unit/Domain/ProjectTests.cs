using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using Xunit;

namespace TaskFlow.Tests.Unit.Domain;

public class ProjectTests
{
    [Fact]
    public void Constructor_WithValidName_StartsActiveAndTrimsName()
    {
        var project = new Project("  Website Redesign  ", "  Q1 marketing site  ");

        Assert.Equal("Website Redesign", project.Name);
        Assert.Equal("Q1 marketing site", project.Description);
        Assert.Equal(ProjectStatus.Active, project.Status);
        Assert.NotEqual(Guid.Empty, project.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Constructor_WithBlankName_ThrowsDomainException(string? name)
    {
        Assert.Throws<DomainException>(() => new Project(name!));
    }

    [Fact]
    public void Constructor_WithBlankDescription_StoresNull()
    {
        var project = new Project("Valid", "   ");

        Assert.Null(project.Description);
    }

    [Fact]
    public void Rename_WithBlankName_ThrowsDomainException()
    {
        var project = new Project("Original");

        Assert.Throws<DomainException>(() => project.Rename("  "));
        Assert.Equal("Original", project.Name);
    }

    [Fact]
    public void Archive_WhenCalled_SetsStatusToArchived()
    {
        var project = new Project("To archive");

        project.Archive();

        Assert.Equal(ProjectStatus.Archived, project.Status);
    }

    [Fact]
    public void Reactivate_AfterArchive_SetsStatusToActive()
    {
        var project = new Project("Toggle");
        project.Archive();

        project.Reactivate();

        Assert.Equal(ProjectStatus.Active, project.Status);
    }
}
