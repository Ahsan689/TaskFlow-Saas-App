using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Members;
using TaskFlow.Domain.Enums;
using TaskFlow.Tests.Integration.Fixtures;
using Xunit;

namespace TaskFlow.Tests.Integration.Api;

/// <summary>
/// Members endpoints over the real HTTP pipeline and SQL Server. Covers the
/// role-based access rules (who may add/change/remove), the Free-plan user limit,
/// the Owner/self guards, and the multi-tenancy proof: one tenant cannot see or
/// touch another tenant's members (404, not 403).
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class MemberEndpointsTests : IAsyncLifetime
{
    private const string OwnerPassword = "Str0ngPass1";
    private readonly TaskFlowApiFactory _factory;

    public MemberEndpointsTests(SqlServerFixture fixture) => _factory = new TaskFlowApiFactory(fixture.ConnectionString);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private static string UniqueEmail(string prefix = "mem") => $"{prefix}-{Guid.NewGuid():N}@test.local";

    /// <summary>Registers a new org and returns a client authenticated as its Owner.</summary>
    private async Task<HttpClient> NewTenantClientAsync()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(UniqueEmail("owner"), OwnerPassword, "Acme Inc", "Acme Owner"));
        response.EnsureSuccessStatusCode();

        var tokens = await response.Content.ReadFromJsonAsync<AuthResult>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    /// <summary>Returns a fresh client authenticated as the given existing user.</summary>
    private async Task<HttpClient> ClientForAsync(string email, string password)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();

        var tokens = await response.Content.ReadFromJsonAsync<AuthResult>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    private static Task<HttpResponseMessage> AddMemberAsync(
        HttpClient client, string email, TenantRole role, string password = OwnerPassword) =>
        client.PostAsJsonAsync("/api/members",
            new AddMemberRequest(email, password, "A Member", role));

    private static async Task<MemberDto> AddAndReadAsync(
        HttpClient client, string email, TenantRole role)
    {
        var response = await AddMemberAsync(client, email, role);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberDto>())!;
    }

    [Fact]
    public async Task Members_WithoutToken_Returns401()
    {
        var anonymous = _factory.CreateClient();

        var response = await anonymous.GetAsync("/api/members");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Add_ThenList_IncludesOwnerAndNewMember()
    {
        var owner = await NewTenantClientAsync();
        var email = UniqueEmail("dev");

        var added = await AddAndReadAsync(owner, email, TenantRole.Member);
        Assert.Equal(email, added.Email);
        Assert.Equal(nameof(TenantRole.Member), added.Role);

        var list = await owner.GetFromJsonAsync<List<MemberDto>>("/api/members");
        Assert.Contains(list!, m => m.Email == email && m.Role == nameof(TenantRole.Member));
        Assert.Contains(list!, m => m.Role == nameof(TenantRole.Owner)); // the registering owner
    }

    [Fact]
    public async Task Add_WithEmailAlreadyRegistered_Returns409()
    {
        var owner = await NewTenantClientAsync();
        var email = UniqueEmail("dupe");
        await AddAndReadAsync(owner, email, TenantRole.Member);

        var again = await AddMemberAsync(owner, email, TenantRole.Member);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Add_WithOwnerRole_Returns400()
    {
        var owner = await NewTenantClientAsync();

        var response = await AddMemberAsync(owner, UniqueEmail("boss"), TenantRole.Owner);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Add_BeyondFreePlanLimit_Returns400()
    {
        var owner = await NewTenantClientAsync(); // owner = member #1 of 5 allowed on Free

        for (var i = 0; i < 4; i++)
        {
            var ok = await AddMemberAsync(owner, UniqueEmail($"m{i}"), TenantRole.Member);
            Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        }

        var overLimit = await AddMemberAsync(owner, UniqueEmail("extra"), TenantRole.Member);
        Assert.Equal(HttpStatusCode.BadRequest, overLimit.StatusCode);
    }

    [Fact]
    public async Task Add_AsViewer_Returns403()
    {
        var owner = await NewTenantClientAsync();
        var viewerEmail = UniqueEmail("viewer");
        await AddAndReadAsync(owner, viewerEmail, TenantRole.Viewer);

        var viewer = await ClientForAsync(viewerEmail, OwnerPassword);
        var response = await AddMemberAsync(viewer, UniqueEmail("nope"), TenantRole.Member);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ChangeRole_ForOwnMember_ChangesTheRole()
    {
        var owner = await NewTenantClientAsync();
        var member = await AddAndReadAsync(owner, UniqueEmail("dev"), TenantRole.Member);

        var response = await owner.PutAsJsonAsync(
            $"/api/members/{member.UserId}/role",
            new UpdateMemberRoleRequest(TenantRole.Admin));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<MemberDto>();
        Assert.Equal(nameof(TenantRole.Admin), updated!.Role);
    }

    [Fact]
    public async Task ChangeRole_ForTheOwner_Returns400()
    {
        var owner = await NewTenantClientAsync();
        // An admin member (not the owner) attempts to change the owner's role.
        var adminEmail = UniqueEmail("admin");
        await AddAndReadAsync(owner, adminEmail, TenantRole.Admin);
        var admin = await ClientForAsync(adminEmail, OwnerPassword);

        var members = await owner.GetFromJsonAsync<List<MemberDto>>("/api/members");
        var ownerMember = members!.Single(m => m.Role == nameof(TenantRole.Owner));

        var response = await admin.PutAsJsonAsync(
            $"/api/members/{ownerMember.UserId}/role",
            new UpdateMemberRoleRequest(TenantRole.Member));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeRole_ToOwnerRole_Returns400()
    {
        var owner = await NewTenantClientAsync();
        var member = await AddAndReadAsync(owner, UniqueEmail("dev"), TenantRole.Member);

        var response = await owner.PutAsJsonAsync(
            $"/api/members/{member.UserId}/role",
            new UpdateMemberRoleRequest(TenantRole.Owner));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeRole_ForAnotherTenantsMember_Returns404()
    {
        var tenantA = await NewTenantClientAsync();
        var aMember = await AddAndReadAsync(tenantA, UniqueEmail("a-dev"), TenantRole.Member);

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.PutAsJsonAsync(
            $"/api/members/{aMember.UserId}/role",
            new UpdateMemberRoleRequest(TenantRole.Admin));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Remove_ForOwnMember_Returns204_ThenListExcludesThem()
    {
        var owner = await NewTenantClientAsync();
        var member = await AddAndReadAsync(owner, UniqueEmail("dev"), TenantRole.Member);

        var removed = await owner.DeleteAsync($"/api/members/{member.UserId}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        var list = await owner.GetFromJsonAsync<List<MemberDto>>("/api/members");
        Assert.DoesNotContain(list!, m => m.UserId == member.UserId);
    }

    [Fact]
    public async Task Remove_Yourself_Returns400()
    {
        var owner = await NewTenantClientAsync();
        var members = await owner.GetFromJsonAsync<List<MemberDto>>("/api/members");
        var self = members!.Single();

        var response = await owner.DeleteAsync($"/api/members/{self.UserId}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Remove_ForAnotherTenantsMember_Returns404_AndKeepsThem()
    {
        var tenantA = await NewTenantClientAsync();
        var aMember = await AddAndReadAsync(tenantA, UniqueEmail("a-dev"), TenantRole.Member);

        var tenantB = await NewTenantClientAsync();
        var response = await tenantB.DeleteAsync($"/api/members/{aMember.UserId}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        // Tenant A's member is still there.
        var list = await tenantA.GetFromJsonAsync<List<MemberDto>>("/api/members");
        Assert.Contains(list!, m => m.UserId == aMember.UserId);
    }
}
