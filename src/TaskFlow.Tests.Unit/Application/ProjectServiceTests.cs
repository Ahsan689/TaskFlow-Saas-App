using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Features.Projects;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using TaskFlow.Infrastructure.Persistence;
using TaskFlow.Infrastructure.Persistence.Interceptors;
using TaskFlow.Tests.Unit.Infrastructure;
using Xunit;

namespace TaskFlow.Tests.Unit.Application;

/// <summary>
/// Unit tests for <see cref="ProjectService"/> against the EF Core in-memory
/// provider. These cover the business logic — plan-limit enforcement and
/// tenant-scoped reads. The same global query filter and save interceptor the
/// real context uses are wired in, so tenant scoping behaves as in production.
/// </summary>
public class ProjectServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTenantContext _tenantContext = new();
    private readonly AppDbContext _db;

    public ProjectServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"projects-{Guid.NewGuid()}")
            .AddInterceptors(new TenancySaveChangesInterceptor(
                _tenantContext, new TestTimeProvider(Now)))
            .Options;

        _db = new AppDbContext(options, _tenantContext);
    }

    private ProjectService CreateSut() => new(_db, _tenantContext, new TestTimeProvider(Now));

    /// <summary>Seeds a tenant on the given plan and makes it the current tenant.</summary>
    private Guid GivenCurrentTenant(PlanType plan)
    {
        _tenantContext.TenantId = null; // a tenant is not tenant-owned
        var tenant = new Tenant("Acme", plan);
        _db.Tenants.Add(tenant);
        _db.SaveChanges();

        _tenantContext.TenantId = tenant.Id;
        return tenant.Id;
    }

    private void SeedProjects(int count)
    {
        for (var i = 0; i < count; i++)
        {
            _db.Projects.Add(new Project($"Seed {i}"));
        }

        _db.SaveChanges();
    }

    /// <summary>Adds a project for the current tenant and returns its id.</summary>
    private Guid SeedProject(string name)
    {
        var project = new Project(name);
        _db.Projects.Add(project);
        _db.SaveChanges();
        return project.Id;
    }

    /// <summary>Adds a task to a project (TenantId stamped by the interceptor).</summary>
    private void SeedTask(Guid projectId, TaskItemStatus status = TaskItemStatus.Todo, DateOnly? dueDate = null)
    {
        var task = new TaskItem(projectId, "Task", null, dueDate);
        if (status != TaskItemStatus.Todo)
        {
            task.MoveTo(status);
        }

        _db.Tasks.Add(task);
        _db.SaveChanges();
    }

    [Fact]
    public async Task CreateAsync_WhenUnderPlanLimit_CreatesProjectForCurrentTenant()
    {
        var tenantId = GivenCurrentTenant(PlanType.Free);
        var sut = CreateSut();

        var dto = await sut.CreateAsync(new CreateProjectRequest("Website", "Marketing site"));

        Assert.Equal("Website", dto.Name);
        Assert.Equal("Marketing site", dto.Description);
        Assert.Equal(nameof(ProjectStatus.Active), dto.Status);

        var saved = await _db.Projects.SingleAsync();
        Assert.Equal(tenantId, saved.TenantId);
        Assert.Equal(dto.Id, saved.Id);
    }

    [Fact]
    public async Task CreateAsync_WhenFreePlanLimitReached_ThrowsDomainException()
    {
        GivenCurrentTenant(PlanType.Free);
        SeedProjects(3); // Free plan allows 3
        var sut = CreateSut();

        await Assert.ThrowsAsync<DomainException>(
            () => sut.CreateAsync(new CreateProjectRequest("One too many", null)));

        Assert.Equal(3, await _db.Projects.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_OnProPlan_AllowsMoreThanFreeLimit()
    {
        GivenCurrentTenant(PlanType.Pro);
        SeedProjects(3);
        var sut = CreateSut();

        var dto = await sut.CreateAsync(new CreateProjectRequest("Fourth", null));

        Assert.Equal("Fourth", dto.Name);
        Assert.Equal(4, await _db.Projects.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_WithNoCurrentTenant_ThrowsInvalidOperation()
    {
        _tenantContext.TenantId = null;
        var sut = CreateSut();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sut.CreateAsync(new CreateProjectRequest("Orphan", null)));
    }

    [Fact]
    public async Task ListAsync_ReturnsOnlyCurrentTenantsProjects_OrderedByName()
    {
        // Tenant B owns a project that must never appear for tenant A.
        _tenantContext.TenantId = null;
        var tenantB = new Tenant("Other", PlanType.Free);
        _db.Tenants.Add(tenantB);
        _db.SaveChanges();
        _tenantContext.TenantId = tenantB.Id;
        _db.Projects.Add(new Project("B-secret"));
        _db.SaveChanges();

        // Tenant A owns two projects.
        GivenCurrentTenant(PlanType.Free);
        _db.Projects.Add(new Project("Banana"));
        _db.Projects.Add(new Project("Apple"));
        _db.SaveChanges();

        var sut = CreateSut();
        var result = await sut.ListAsync();

        Assert.Equal(new[] { "Apple", "Banana" }, result.Select(p => p.Name));
    }

    [Fact]
    public async Task ListAsync_IncludesTaskCountsPerProject()
    {
        // "today" is 2026-01-01 (the fixed test clock).
        GivenCurrentTenant(PlanType.Free);
        var alpha = SeedProject("Alpha");
        SeedProject("Beta"); // no tasks → all counts zero

        SeedTask(alpha, TaskItemStatus.Done); // done, no due date
        SeedTask(alpha, TaskItemStatus.Done, new DateOnly(2025, 1, 1)); // done + past due → NOT overdue
        SeedTask(alpha, TaskItemStatus.Todo, new DateOnly(2025, 12, 1)); // overdue
        SeedTask(alpha, TaskItemStatus.Todo, new DateOnly(2026, 6, 1)); // future
        SeedTask(alpha, TaskItemStatus.InProgress); // no due date

        var result = await CreateSut().ListAsync();

        var a = result.Single(p => p.Name == "Alpha");
        Assert.Equal(5, a.TaskCount);
        Assert.Equal(2, a.DoneCount);
        Assert.Equal(1, a.OverdueCount);

        var b = result.Single(p => p.Name == "Beta");
        Assert.Equal(0, b.TaskCount);
        Assert.Equal(0, b.DoneCount);
        Assert.Equal(0, b.OverdueCount);
    }

    [Fact]
    public async Task GetAsync_IncludesTaskCounts()
    {
        GivenCurrentTenant(PlanType.Free);
        var id = SeedProject("Mine");
        SeedTask(id, TaskItemStatus.Done);
        SeedTask(id, TaskItemStatus.Todo, new DateOnly(2025, 12, 1)); // overdue

        var result = await CreateSut().GetAsync(id);

        Assert.NotNull(result);
        Assert.Equal(2, result!.TaskCount);
        Assert.Equal(1, result.DoneCount);
        Assert.Equal(1, result.OverdueCount);
    }

    [Fact]
    public async Task GetAsync_ForProjectOfAnotherTenant_ReturnsNull()
    {
        _tenantContext.TenantId = null;
        var tenantB = new Tenant("Other", PlanType.Free);
        _db.Tenants.Add(tenantB);
        _db.SaveChanges();
        _tenantContext.TenantId = tenantB.Id;
        var bProject = new Project("B-only");
        _db.Projects.Add(bProject);
        _db.SaveChanges();

        // Switch to tenant A and try to read tenant B's project by its real id.
        GivenCurrentTenant(PlanType.Free);
        var sut = CreateSut();

        var result = await sut.GetAsync(bProject.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_ForOwnProject_ReturnsDto()
    {
        GivenCurrentTenant(PlanType.Free);
        var sut = CreateSut();
        var created = await sut.CreateAsync(new CreateProjectRequest("Mine", null));

        var result = await sut.GetAsync(created.Id);

        Assert.NotNull(result);
        Assert.Equal(created.Id, result!.Id);
        Assert.Equal("Mine", result.Name);
    }

    [Fact]
    public async Task UpdateAsync_ForOwnProject_ChangesNameAndDescription()
    {
        GivenCurrentTenant(PlanType.Free);
        var sut = CreateSut();
        var created = await sut.CreateAsync(new CreateProjectRequest("Old", "old desc"));

        var updated = await sut.UpdateAsync(created.Id, new UpdateProjectRequest("New", "new desc"));

        Assert.NotNull(updated);
        Assert.Equal("New", updated!.Name);
        Assert.Equal("new desc", updated.Description);
    }

    [Fact]
    public async Task UpdateAsync_ForProjectOfAnotherTenant_ReturnsNull()
    {
        _tenantContext.TenantId = null;
        var tenantB = new Tenant("Other", PlanType.Free);
        _db.Tenants.Add(tenantB);
        _db.SaveChanges();
        _tenantContext.TenantId = tenantB.Id;
        var bProject = new Project("B-only");
        _db.Projects.Add(bProject);
        _db.SaveChanges();

        GivenCurrentTenant(PlanType.Free);
        var sut = CreateSut();

        var result = await sut.UpdateAsync(bProject.Id, new UpdateProjectRequest("Hacked", null));

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_ForOwnProject_RemovesItAndReturnsTrue()
    {
        GivenCurrentTenant(PlanType.Free);
        var sut = CreateSut();
        var created = await sut.CreateAsync(new CreateProjectRequest("Delete me", null));

        var deleted = await sut.DeleteAsync(created.Id);

        Assert.True(deleted);
        Assert.Equal(0, await _db.Projects.CountAsync());
    }

    [Fact]
    public async Task DeleteAsync_ForProjectOfAnotherTenant_ReturnsFalse()
    {
        _tenantContext.TenantId = null;
        var tenantB = new Tenant("Other", PlanType.Free);
        _db.Tenants.Add(tenantB);
        _db.SaveChanges();
        _tenantContext.TenantId = tenantB.Id;
        var bProject = new Project("B-only");
        _db.Projects.Add(bProject);
        _db.SaveChanges();

        GivenCurrentTenant(PlanType.Free);
        var sut = CreateSut();

        var deleted = await sut.DeleteAsync(bProject.Id);

        Assert.False(deleted);

        // Tenant B's project is still there.
        _tenantContext.TenantId = tenantB.Id;
        Assert.Equal(1, await _db.Projects.CountAsync());
    }
}
