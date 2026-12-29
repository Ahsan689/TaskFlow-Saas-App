using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Projects;
using TaskFlow.Application.Features.Tasks;
using TaskFlow.Domain.Enums;
using TaskFlow.Tests.Integration.Fixtures;
using Xunit;

namespace TaskFlow.Tests.Integration.Api;

/// <summary>
/// Projects endpoints over the real HTTP pipeline and SQL Server, including the
/// critical multi-tenancy proof: one tenant cannot see another tenant's project
/// (404, not 403). Each "tenant" is a freshly registered org whose access token
/// is attached as a bearer token.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class ProjectEndpointsTests : IAsyncLifetime
{
    private readonly TaskFlowApiFactory _factory;

    public ProjectEndpointsTests(SqlServerFixture fixture) => _factory = new TaskFlowApiFactory(fixture.ConnectionString);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private static string UniqueEmail() => $"proj-{Guid.NewGuid():N}@test.local";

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

    private static Task<HttpResponseMessage> CreateProjectAsync(HttpClient client, string name) =>
        client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(name, null));

    [Fact]
    public async Task Projects_WithoutToken_Returns401()
    {
        var anonymous = _factory.CreateClient();

        var response = await anonymous.GetAsync("/api/projects");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_ThenList_ReturnsTheProjectForItsTenant()
    {
        var client = await NewTenantClientAsync();

        var created = await CreateProjectAsync(client, "Website");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await created.Content.ReadFromJsonAsync<ProjectDto>();
        Assert.Equal("Website", dto!.Name);

        var list = await client.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        Assert.Contains(list!, p => p.Id == dto.Id && p.Name == "Website");
    }

    [Fact]
    public async Task List_IncludesTaskCountsForTheProject()
    {
        var client = await NewTenantClientAsync();
        var created = await CreateProjectAsync(client, "Website");
        var project = await created.Content.ReadFromJsonAsync<ProjectDto>();
        var tasksBase = $"/api/projects/{project!.Id}/tasks";

        // One Done, one overdue (past due, Todo), one future (Todo).
        var doneTask = await client.PostAsJsonAsync(tasksBase, new CreateTaskRequest("Done one", null));
        var doneDto = await doneTask.Content.ReadFromJsonAsync<TaskDto>();
        await client.PatchAsJsonAsync(
            $"{tasksBase}/{doneDto!.Id}/status", new UpdateTaskStatusRequest(TaskItemStatus.Done));
        await client.PostAsJsonAsync(tasksBase, new CreateTaskRequest("Overdue", null, new DateOnly(2020, 1, 1)));
        await client.PostAsJsonAsync(tasksBase, new CreateTaskRequest("Future", null, new DateOnly(2999, 1, 1)));

        var list = await client.GetFromJsonAsync<List<ProjectDto>>("/api/projects");
        var p = list!.Single(x => x.Id == project.Id);

        Assert.Equal(3, p.TaskCount);
        Assert.Equal(1, p.DoneCount);
        Assert.Equal(1, p.OverdueCount);
    }

    [Fact]
    public async Task Get_ForAnotherTenantsProject_Returns404_NotLeakingExistence()
    {
        // Tenant A creates a project.
        var tenantA = await NewTenantClientAsync();
        var created = await CreateProjectAsync(tenantA, "A-only");
        var dto = await created.Content.ReadFromJsonAsync<ProjectDto>();

        // Tenant B asks for it by its real id.
        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.GetAsync($"/api/projects/{dto!.Id}");

        // 404 (not 403): the id exists, but B must not be able to tell.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_DoesNotIncludeAnotherTenantsProjects()
    {
        var tenantA = await NewTenantClientAsync();
        await CreateProjectAsync(tenantA, "A-secret");

        var tenantB = await NewTenantClientAsync();
        var bList = await tenantB.GetFromJsonAsync<List<ProjectDto>>("/api/projects");

        Assert.DoesNotContain(bList!, p => p.Name == "A-secret");
    }

    [Fact]
    public async Task Create_BeyondFreePlanLimit_Returns400()
    {
        var client = await NewTenantClientAsync();

        // Free plan allows 3 projects.
        for (var i = 0; i < 3; i++)
        {
            var ok = await CreateProjectAsync(client, $"Project {i}");
            Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        }

        var overLimit = await CreateProjectAsync(client, "One too many");
        Assert.Equal(HttpStatusCode.BadRequest, overLimit.StatusCode);
    }

    private static async Task<ProjectDto> CreateAndReadAsync(HttpClient client, string name)
    {
        var response = await CreateProjectAsync(client, name);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProjectDto>())!;
    }

    [Fact]
    public async Task Update_ForOwnProject_ChangesNameAndDescription()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateAndReadAsync(client, "Old name");

        var response = await client.PutAsJsonAsync(
            $"/api/projects/{project.Id}",
            new UpdateProjectRequest("New name", "New description"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ProjectDto>();
        Assert.Equal("New name", updated!.Name);
        Assert.Equal("New description", updated.Description);
    }

    [Fact]
    public async Task Update_WithBlankName_Returns400()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateAndReadAsync(client, "Valid");

        var response = await client.PutAsJsonAsync(
            $"/api/projects/{project.Id}",
            new UpdateProjectRequest("   ", null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_ForAnotherTenantsProject_Returns404()
    {
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateAndReadAsync(tenantA, "A-only");

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.PutAsJsonAsync(
            $"/api/projects/{aProject.Id}",
            new UpdateProjectRequest("Hacked", null));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ForOwnProject_Returns204_ThenGetReturns404()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateAndReadAsync(client, "Delete me");

        var deleted = await client.DeleteAsync($"/api/projects/{project.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var get = await client.GetAsync($"/api/projects/{project.Id}");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Delete_ProjectWithTasks_Returns204_CascadingTheTasks()
    {
        var client = await NewTenantClientAsync();
        var project = await CreateAndReadAsync(client, "Has tasks");

        // Add a task so the delete must cascade; without the FK cascade this would
        // fail with a constraint violation.
        var addTask = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/tasks",
            new { title = "A task" });
        addTask.EnsureSuccessStatusCode();

        var deleted = await client.DeleteAsync($"/api/projects/{project.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task Delete_ForAnotherTenantsProject_Returns404_AndKeepsIt()
    {
        var tenantA = await NewTenantClientAsync();
        var aProject = await CreateAndReadAsync(tenantA, "A-only");

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.DeleteAsync($"/api/projects/{aProject.Id}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        // Tenant A's project is still there.
        var get = await tenantA.GetAsync($"/api/projects/{aProject.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }
}
