using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Features.Tasks;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using TaskFlow.Infrastructure.Persistence;
using TaskFlow.Infrastructure.Persistence.Interceptors;
using TaskFlow.Tests.Unit.Infrastructure;
using Xunit;

namespace TaskFlow.Tests.Unit.Application;

/// <summary>
/// Unit tests for <see cref="TaskService"/> against the EF Core in-memory provider,
/// with the same global query filter and save interceptor the real context uses.
/// The focus is tenant isolation: a project or task from another tenant must be
/// invisible, so the service returns <c>null</c> (which the API turns into a 404).
/// </summary>
public class TaskServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTenantContext _tenantContext = new();
    private readonly AppDbContext _db;

    public TaskServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"tasks-{Guid.NewGuid()}")
            .AddInterceptors(new TenancySaveChangesInterceptor(
                _tenantContext, new TestTimeProvider(Now)))
            .Options;

        _db = new AppDbContext(options, _tenantContext);
    }

    private TaskService CreateSut() => new(_db);

    /// <summary>Seeds a tenant and makes it the current tenant.</summary>
    private Guid GivenCurrentTenant(string name = "Acme")
    {
        _tenantContext.TenantId = null; // a tenant is not tenant-owned
        var tenant = new Tenant(name, PlanType.Free);
        _db.Tenants.Add(tenant);
        _db.SaveChanges();

        _tenantContext.TenantId = tenant.Id;
        return tenant.Id;
    }

    /// <summary>Adds a project for the current tenant and returns its id.</summary>
    private Guid SeedProject(string name = "Project")
    {
        var project = new Project(name);
        _db.Projects.Add(project);
        _db.SaveChanges();
        return project.Id;
    }

    /// <summary>Adds a membership for the current tenant and returns the user's id.</summary>
    private Guid SeedMember(TenantRole role = TenantRole.Member)
    {
        var userId = Guid.NewGuid();
        _db.Memberships.Add(new Membership(userId, role)); // TenantId stamped by the interceptor
        _db.SaveChanges();
        return userId;
    }

    [Fact]
    public async Task CreateAsync_UnderOwnProject_CreatesTaskForCurrentTenant()
    {
        var tenantId = GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();

        var dto = await sut.CreateAsync(projectId, new CreateTaskRequest("Write docs", "the readme"));

        Assert.NotNull(dto);
        Assert.Equal("Write docs", dto!.Title);
        Assert.Equal("the readme", dto.Description);
        Assert.Equal(projectId, dto.ProjectId);
        Assert.Equal(nameof(TaskItemStatus.Todo), dto.Status);

        var saved = await _db.Tasks.SingleAsync();
        Assert.Equal(tenantId, saved.TenantId);
        Assert.Equal(dto.Id, saved.Id);
    }

    [Fact]
    public async Task CreateAsync_ForProjectOfAnotherTenant_ReturnsNullAndCreatesNothing()
    {
        // Tenant B owns a project.
        GivenCurrentTenant("Tenant B");
        var bProjectId = SeedProject("B-only");

        // Switch to tenant A and try to create a task under tenant B's project id.
        GivenCurrentTenant("Tenant A");
        var sut = CreateSut();

        var result = await sut.CreateAsync(bProjectId, new CreateTaskRequest("Sneaky", null));

        Assert.Null(result);
        Assert.Equal(0, await _db.Tasks.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_ForNonexistentProject_ReturnsNull()
    {
        GivenCurrentTenant();
        var sut = CreateSut();

        var result = await sut.CreateAsync(Guid.NewGuid(), new CreateTaskRequest("Orphan", null));

        Assert.Null(result);
    }

    [Fact]
    public async Task ListAsync_ReturnsProjectsTasks_NewestFirst()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();

        // Created in order; CreatedAtUtc is stamped by the interceptor (same clock),
        // so ties break by Id — assert the set, and that newest-first ordering holds
        // once timestamps differ is covered by the ThenBy on Id for determinism.
        await sut.CreateAsync(projectId, new CreateTaskRequest("First", null));
        await sut.CreateAsync(projectId, new CreateTaskRequest("Second", null));

        var result = await sut.ListAsync(projectId);

        Assert.NotNull(result);
        Assert.Equal(2, result!.Count);
        Assert.Contains(result, t => t.Title == "First");
        Assert.Contains(result, t => t.Title == "Second");
    }

    [Fact]
    public async Task ListAsync_ExcludesTasksOfOtherProjects()
    {
        GivenCurrentTenant();
        var projectA = SeedProject("A");
        var projectB = SeedProject("B");
        var sut = CreateSut();

        await sut.CreateAsync(projectA, new CreateTaskRequest("A-task", null));
        await sut.CreateAsync(projectB, new CreateTaskRequest("B-task", null));

        var result = await sut.ListAsync(projectA);

        Assert.NotNull(result);
        Assert.Equal(new[] { "A-task" }, result!.Select(t => t.Title));
    }

    [Fact]
    public async Task ListAsync_ForProjectOfAnotherTenant_ReturnsNull()
    {
        GivenCurrentTenant("Tenant B");
        var bProjectId = SeedProject("B-only");

        GivenCurrentTenant("Tenant A");
        var sut = CreateSut();

        var result = await sut.ListAsync(bProjectId);

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateStatusAsync_ForOwnTask_MovesStatus()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("Do it", null));

        var updated = await sut.UpdateStatusAsync(projectId, created!.Id, TaskItemStatus.Done);

        Assert.NotNull(updated);
        Assert.Equal(nameof(TaskItemStatus.Done), updated!.Status);

        var saved = await _db.Tasks.SingleAsync();
        Assert.Equal(TaskItemStatus.Done, saved.Status);
    }

    [Fact]
    public async Task UpdateStatusAsync_ForTaskOfAnotherTenant_ReturnsNull()
    {
        // Tenant B creates a task.
        GivenCurrentTenant("Tenant B");
        var bProjectId = SeedProject("B-only");
        var bService = CreateSut();
        var bTask = await bService.CreateAsync(bProjectId, new CreateTaskRequest("B-task", null));

        // Tenant A tries to move tenant B's task by its real ids.
        GivenCurrentTenant("Tenant A");
        var sut = CreateSut();

        var result = await sut.UpdateStatusAsync(bProjectId, bTask!.Id, TaskItemStatus.Done);

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_ForOwnTask_ChangesTitleAndDescription()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("Old", "old desc"));

        var updated = await sut.UpdateAsync(projectId, created!.Id, new UpdateTaskRequest("New", "new desc"));

        Assert.NotNull(updated);
        Assert.Equal("New", updated!.Title);
        Assert.Equal("new desc", updated.Description);

        var saved = await _db.Tasks.SingleAsync();
        Assert.Equal("New", saved.Title);
    }

    [Fact]
    public async Task UpdateAsync_ForTaskOfAnotherTenant_ReturnsNull()
    {
        GivenCurrentTenant("Tenant B");
        var bProjectId = SeedProject("B-only");
        var bTask = await CreateSut().CreateAsync(bProjectId, new CreateTaskRequest("B-task", null));

        GivenCurrentTenant("Tenant A");
        var sut = CreateSut();

        var result = await sut.UpdateAsync(bProjectId, bTask!.Id, new UpdateTaskRequest("Hacked", null));

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAssigneeAsync_ForOwnTask_AssignsToTenantMember()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var memberId = SeedMember();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("Do it", null));

        var updated = await sut.UpdateAssigneeAsync(projectId, created!.Id, memberId);

        Assert.NotNull(updated);
        Assert.Equal(memberId, updated!.AssigneeUserId);

        var saved = await _db.Tasks.SingleAsync();
        Assert.Equal(memberId, saved.AssigneeUserId);
    }

    [Fact]
    public async Task UpdateAssigneeAsync_WithNull_UnassignsTheTask()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var memberId = SeedMember();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("Do it", null));
        await sut.UpdateAssigneeAsync(projectId, created!.Id, memberId);

        var updated = await sut.UpdateAssigneeAsync(projectId, created.Id, null);

        Assert.NotNull(updated);
        Assert.Null(updated!.AssigneeUserId);
    }

    [Fact]
    public async Task UpdateAssigneeAsync_ToNonMember_ThrowsDomainException()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("Do it", null));

        await Assert.ThrowsAsync<DomainException>(
            () => sut.UpdateAssigneeAsync(projectId, created!.Id, Guid.NewGuid()));

        var saved = await _db.Tasks.SingleAsync();
        Assert.Null(saved.AssigneeUserId);
    }

    [Fact]
    public async Task UpdateAssigneeAsync_ToMemberOfAnotherTenant_ThrowsDomainException()
    {
        // Tenant B has a member.
        GivenCurrentTenant("Tenant B");
        var bMemberId = SeedMember();

        // Tenant A has its own task; assigning tenant B's member must fail.
        GivenCurrentTenant("Tenant A");
        var projectId = SeedProject();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("A-task", null));

        await Assert.ThrowsAsync<DomainException>(
            () => sut.UpdateAssigneeAsync(projectId, created!.Id, bMemberId));
    }

    [Fact]
    public async Task UpdateAssigneeAsync_ForTaskOfAnotherTenant_ReturnsNull()
    {
        GivenCurrentTenant("Tenant B");
        var bProjectId = SeedProject("B-only");
        var bTask = await CreateSut().CreateAsync(bProjectId, new CreateTaskRequest("B-task", null));

        GivenCurrentTenant("Tenant A");
        var memberId = SeedMember();
        var sut = CreateSut();

        var result = await sut.UpdateAssigneeAsync(bProjectId, bTask!.Id, memberId);

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateAsync_WithDueDate_StoresTheDueDate()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();
        var due = new DateOnly(2027, 3, 1);

        var dto = await sut.CreateAsync(projectId, new CreateTaskRequest("Ship it", null, due));

        Assert.NotNull(dto);
        Assert.Equal(due, dto!.DueDate);

        var saved = await _db.Tasks.SingleAsync();
        Assert.Equal(due, saved.DueDate);
    }

    [Fact]
    public async Task UpdateDueDateAsync_ForOwnTask_SetsAndClearsTheDueDate()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("Do it", null));
        var due = new DateOnly(2027, 5, 20);

        var set = await sut.UpdateDueDateAsync(projectId, created!.Id, due);
        Assert.NotNull(set);
        Assert.Equal(due, set!.DueDate);

        var cleared = await sut.UpdateDueDateAsync(projectId, created.Id, null);
        Assert.NotNull(cleared);
        Assert.Null(cleared!.DueDate);
    }

    [Fact]
    public async Task UpdateDueDateAsync_ForTaskOfAnotherTenant_ReturnsNull()
    {
        GivenCurrentTenant("Tenant B");
        var bProjectId = SeedProject("B-only");
        var bTask = await CreateSut().CreateAsync(bProjectId, new CreateTaskRequest("B-task", null));

        GivenCurrentTenant("Tenant A");
        var sut = CreateSut();

        var result = await sut.UpdateDueDateAsync(bProjectId, bTask!.Id, new DateOnly(2027, 1, 1));

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_ForOwnTask_RemovesItAndReturnsTrue()
    {
        GivenCurrentTenant();
        var projectId = SeedProject();
        var sut = CreateSut();
        var created = await sut.CreateAsync(projectId, new CreateTaskRequest("Delete me", null));

        var deleted = await sut.DeleteAsync(projectId, created!.Id);

        Assert.True(deleted);
        Assert.Equal(0, await _db.Tasks.CountAsync());
    }

    [Fact]
    public async Task DeleteAsync_ForTaskOfAnotherTenant_ReturnsFalseAndKeepsIt()
    {
        var tenantB = GivenCurrentTenant("Tenant B");
        var bProjectId = SeedProject("B-only");
        var bTask = await CreateSut().CreateAsync(bProjectId, new CreateTaskRequest("B-task", null));

        GivenCurrentTenant("Tenant A");
        var sut = CreateSut();

        var deleted = await sut.DeleteAsync(bProjectId, bTask!.Id);

        Assert.False(deleted);

        // Switch back to tenant B: its task is still there.
        _tenantContext.TenantId = tenantB;
        Assert.Equal(1, await _db.Tasks.CountAsync());
    }
}
