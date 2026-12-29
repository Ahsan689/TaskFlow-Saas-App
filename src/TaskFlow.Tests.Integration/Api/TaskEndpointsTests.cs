using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Members;
using TaskFlow.Application.Features.Projects;
using TaskFlow.Application.Features.Tasks;
using TaskFlow.Domain.Enums;
using TaskFlow.Tests.Integration.Fixtures;
using Xunit;

namespace TaskFlow.Tests.Integration.Api;

/// <summary>
/// Tasks endpoints over the real HTTP pipeline and SQL Server, including the
/// multi-tenancy proof: one tenant cannot read, create, or update tasks under
/// another tenant's project (404, not 403). Each "tenant" is a freshly registered
/// org whose access token is attached as a bearer token.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class TaskEndpointsTests : IAsyncLifetime
{
    private readonly TaskFlowApiFactory _factory;

    public TaskEndpointsTests(SqlServerFixture fixture) => _factory = new TaskFlowApiFactory(fixture.ConnectionString);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private static string UniqueEmail() => $"task-{Guid.NewGuid():N}@test.local";

    /// <summary>Registers a new org (and thus a new tenant) and returns a client authenticated as its Owner.</summary>
    private async Task<HttpClient> NewTenantClientAsync()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(UniqueEmail(), "Str0ngPass1", "Acme Inc", null));
        response.EnsureSuccessStatusCode();

        var tokens = await response.Content.ReadFromJsonAsync<AuthResult>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    private static async Task<ProjectDto> CreateProjectAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(name, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProjectDto>())!;
    }

    private static Task<HttpResponseMessage> CreateTaskAsync(HttpClient client, Guid projectId, string title) =>
        client.PostAsJsonAsync($"/api/projects/{projectId}/tasks", new CreateTaskRequest(title, null));

    private static async Task<TaskDto> CreateTaskReadAsync(HttpClient client, Guid projectId, string title)
    {
        var response = await CreateTaskAsync(client, projectId, title);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TaskDto>())!;
    }

    private const string MemberPassword = "Str0ngPass1";

    /// <summary>Adds a member to the caller's tenant and returns it.</summary>
    private static async Task<MemberDto> AddMemberAsync(HttpClient client, TenantRole role = TenantRole.Member)
    {
        var response = await client.PostAsJsonAsync("/api/members",
            new AddMemberRequest(UniqueEmail(), MemberPassword, "A Member", role));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberDto>())!;
    }

    /// <summary>Returns a client authenticated as the given existing user.</summary>
    private async Task<HttpClient> ClientForAsync(string email)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, MemberPassword));
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<AuthResult>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    [Fact]
    public async Task Tasks_WithoutToken_Returns401()
    {
        var anonymous = _factory.CreateClient();

        var response = await anonymous.GetAsync($"/api/projects/{Guid.NewGuid()}/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_ThenList_ReturnsTheTaskForItsProject()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");

        var created = await CreateTaskAsync(client, project.Id, "Write copy");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var task = await created.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Equal("Write copy", task!.Title);
        Assert.Equal(project.Id, task.ProjectId);
        Assert.Equal(nameof(TaskItemStatus.Todo), task.Status);

        var list = await client.GetFromJsonAsync<List<TaskDto>>($"/api/projects/{project.Id}/tasks");
        Assert.Contains(list!, t => t.Id == task.Id && t.Title == "Write copy");
    }

    [Fact]
    public async Task Create_ForAnotherTenantsProject_Returns404_AndCreatesNothing()
    {
        // Tenant A owns a project.
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");

        // Tenant B tries to add a task under A's project by its real id.
        var tenantB = await NewTenantClientAsync();
        var response = await CreateTaskAsync(tenantB, aProject.Id, "Sneaky");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        // A's project still has no tasks.
        var aList = await tenantA.GetFromJsonAsync<List<TaskDto>>($"/api/projects/{aProject.Id}/tasks");
        Assert.Empty(aList!);
    }

    [Fact]
    public async Task List_ForAnotherTenantsProject_Returns404_NotLeakingExistence()
    {
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");
        await CreateTaskAsync(tenantA, aProject.Id, "A-secret");

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.GetAsync($"/api/projects/{aProject.Id}/tasks");

        // 404 (not 403): the project exists, but B must not be able to tell.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateStatus_ForOwnTask_MovesItToDone()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var created = await CreateTaskAsync(client, project.Id, "Ship it");
        var task = await created.Content.ReadFromJsonAsync<TaskDto>();

        var response = await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task!.Id}/status",
            new UpdateTaskStatusRequest(TaskItemStatus.Done));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Equal(nameof(TaskItemStatus.Done), updated!.Status);
    }

    [Fact]
    public async Task UpdateStatus_ForAnotherTenantsTask_Returns404()
    {
        // Tenant A owns a project and a task.
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");
        var created = await CreateTaskAsync(tenantA, aProject.Id, "A-task");
        var aTask = await created.Content.ReadFromJsonAsync<TaskDto>();

        // Tenant B tries to move A's task by its real ids.
        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.PatchAsJsonAsync(
            $"/api/projects/{aProject.Id}/tasks/{aTask!.Id}/status",
            new UpdateTaskStatusRequest(TaskItemStatus.Done));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithBlankTitle_Returns400()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");

        var response = await CreateTaskAsync(client, project.Id, "   ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateStatus_WithUnknownStatus_Returns400()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var created = await CreateTaskAsync(client, project.Id, "A-task");
        var task = await created.Content.ReadFromJsonAsync<TaskDto>();

        var response = await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task!.Id}/status",
            new UpdateTaskStatusRequest((TaskItemStatus)99));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_ForOwnTask_ChangesTitleAndDescription()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var created = await CreateTaskAsync(client, project.Id, "Old title");
        var task = await created.Content.ReadFromJsonAsync<TaskDto>();

        var response = await client.PutAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task!.Id}",
            new UpdateTaskRequest("New title", "New description"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Equal("New title", updated!.Title);
        Assert.Equal("New description", updated.Description);
    }

    [Fact]
    public async Task Update_WithBlankTitle_Returns400()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var created = await CreateTaskAsync(client, project.Id, "Valid");
        var task = await created.Content.ReadFromJsonAsync<TaskDto>();

        var response = await client.PutAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task!.Id}",
            new UpdateTaskRequest("   ", null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_ForAnotherTenantsTask_Returns404()
    {
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");
        var created = await CreateTaskAsync(tenantA, aProject.Id, "A-task");
        var aTask = await created.Content.ReadFromJsonAsync<TaskDto>();

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.PutAsJsonAsync(
            $"/api/projects/{aProject.Id}/tasks/{aTask!.Id}",
            new UpdateTaskRequest("Hacked", null));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Assign_ToTenantMember_Returns200_WithAssignee()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var task = await CreateTaskReadAsync(client, project.Id, "Build it");
        var member = await AddMemberAsync(client);

        var response = await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task.Id}/assignee",
            new UpdateTaskAssigneeRequest(member.UserId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Equal(member.UserId, updated!.AssigneeUserId);
    }

    [Fact]
    public async Task Assign_ThenUnassign_ClearsTheAssignee()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var task = await CreateTaskReadAsync(client, project.Id, "Build it");
        var member = await AddMemberAsync(client);
        await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task.Id}/assignee",
            new UpdateTaskAssigneeRequest(member.UserId));

        var response = await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task.Id}/assignee",
            new UpdateTaskAssigneeRequest(null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Null(updated!.AssigneeUserId);
    }

    [Fact]
    public async Task Assign_ToNonMember_Returns400()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var task = await CreateTaskReadAsync(client, project.Id, "Build it");

        var response = await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task.Id}/assignee",
            new UpdateTaskAssigneeRequest(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Assign_ToAnotherTenantsUser_Returns400()
    {
        // Tenant B has a member.
        var tenantB = await NewTenantClientAsync();
        var bMember = await AddMemberAsync(tenantB);

        // Tenant A cannot assign its task to tenant B's user.
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");
        var aTask = await CreateTaskReadAsync(tenantA, aProject.Id, "A-task");

        var response = await tenantA.PatchAsJsonAsync(
            $"/api/projects/{aProject.Id}/tasks/{aTask.Id}/assignee",
            new UpdateTaskAssigneeRequest(bMember.UserId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Assign_ForAnotherTenantsTask_Returns404()
    {
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");
        var aTask = await CreateTaskReadAsync(tenantA, aProject.Id, "A-task");

        var tenantB = await NewTenantClientAsync();
        var bMember = await AddMemberAsync(tenantB);
        var response = await tenantB.PatchAsJsonAsync(
            $"/api/projects/{aProject.Id}/tasks/{aTask.Id}/assignee",
            new UpdateTaskAssigneeRequest(bMember.UserId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Assign_AsViewer_Returns403()
    {
        var owner = await NewTenantClientAsync();
        var project = await CreateProjectAsync(owner, "Website");
        var task = await CreateTaskReadAsync(owner, project.Id, "Build it");
        var viewer = await AddMemberAsync(owner, TenantRole.Viewer);
        var viewerClient = await ClientForAsync(viewer.Email);

        var response = await viewerClient.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task.Id}/assignee",
            new UpdateTaskAssigneeRequest(viewer.UserId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithDueDate_Returns201_WithTheDueDate()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var due = new DateOnly(2027, 2, 14);

        var response = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/tasks",
            new CreateTaskRequest("Launch", null, due));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var task = await response.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Equal(due, task!.DueDate);
    }

    [Fact]
    public async Task UpdateDueDate_SetThenClear_RoundTrips()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var task = await CreateTaskReadAsync(client, project.Id, "Plan it");
        var due = new DateOnly(2027, 6, 30);

        var set = await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task.Id}/due-date",
            new UpdateTaskDueDateRequest(due));
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var withDue = await set.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Equal(due, withDue!.DueDate);

        var clear = await client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/tasks/{task.Id}/due-date",
            new UpdateTaskDueDateRequest(null));
        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        var cleared = await clear.Content.ReadFromJsonAsync<TaskDto>();
        Assert.Null(cleared!.DueDate);
    }

    [Fact]
    public async Task UpdateDueDate_ForAnotherTenantsTask_Returns404()
    {
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");
        var aTask = await CreateTaskReadAsync(tenantA, aProject.Id, "A-task");

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.PatchAsJsonAsync(
            $"/api/projects/{aProject.Id}/tasks/{aTask.Id}/due-date",
            new UpdateTaskDueDateRequest(new DateOnly(2027, 1, 1)));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ForOwnTask_Returns204_AndRemovesItFromTheList()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateProjectAsync(client, "Website");
        var created = await CreateTaskAsync(client, project.Id, "Delete me");
        var task = await created.Content.ReadFromJsonAsync<TaskDto>();

        var response = await client.DeleteAsync($"/api/projects/{project.Id}/tasks/{task!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var list = await client.GetFromJsonAsync<List<TaskDto>>($"/api/projects/{project.Id}/tasks");
        Assert.Empty(list!);
    }

    [Fact]
    public async Task Delete_ForAnotherTenantsTask_Returns404_AndKeepsIt()
    {
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateProjectAsync(tenantA, "A-only");
        var created = await CreateTaskAsync(tenantA, aProject.Id, "A-task");
        var aTask = await created.Content.ReadFromJsonAsync<TaskDto>();

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.DeleteAsync($"/api/projects/{aProject.Id}/tasks/{aTask!.Id}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        // Tenant A's task is still there.
        var aList = await tenantA.GetFromJsonAsync<List<TaskDto>>($"/api/projects/{aProject.Id}/tasks");
        Assert.Contains(aList!, t => t.Id == aTask.Id);
    }
}
