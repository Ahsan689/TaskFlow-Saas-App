using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Projects;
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
}
