using Microsoft.EntityFrameworkCore;
using TaskFlow.Domain.Entities;
using TaskFlow.Infrastructure.Persistence;
using TaskFlow.Tests.Integration.Fixtures;
using Xunit;

namespace TaskFlow.Tests.Integration.Persistence;

/// <summary>
/// Proves tenant isolation against a real SQL Server (CLAUDE.md multi-tenancy
/// rule 5, at the persistence layer). The unit tests cover the same logic on the
/// in-memory provider; these confirm it holds on the actual engine — the applied
/// migration, real query-filter SQL, and <c>ExecuteUpdate</c>/<c>ExecuteDelete</c>
/// honoring the filter.
///
/// <para>
/// Each test uses its own freshly generated tenant ids, so the shared database
/// never lets one test's rows affect another's. Endpoint-level "expect 404"
/// isolation tests come later, once authentication and controllers exist.
/// </para>
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class TenantIsolationTests
{
    private readonly SqlServerFixture _fixture;

    public TenantIsolationTests(SqlServerFixture fixture) => _fixture = fixture;

    private AppDbContext ContextFor(Guid tenantId) =>
        _fixture.CreateContext(new TestTenantContext { TenantId = tenantId });

    [Fact]
    public async Task Query_AsTenantA_ReturnsOnlyTenantAProjects()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        await using (var ctx = ContextFor(tenantA))
        {
            ctx.Projects.Add(new Project("A-Website"));
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = ContextFor(tenantB))
        {
            ctx.Projects.Add(new Project("B-Website"));
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = ContextFor(tenantA))
        {
            var projects = await ctx.Projects.ToListAsync();

            Assert.Single(projects);
            Assert.Equal("A-Website", projects[0].Name);
            Assert.All(projects, p => Assert.Equal(tenantA, p.TenantId));
        }
    }

    [Fact]
    public async Task FindProject_FromAnotherTenant_ReturnsNull()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        Guid bProjectId;
        await using (var ctx = ContextFor(tenantB))
        {
            var project = new Project("B-Secret");
            ctx.Projects.Add(project);
            await ctx.SaveChangesAsync();
            bProjectId = project.Id;
        }

        // Tenant A asks for tenant B's project by its exact id and must see nothing.
        // This is the basis for returning 404 (not 403) at the API boundary.
        await using (var ctx = ContextFor(tenantA))
        {
            var found = await ctx.Projects.FirstOrDefaultAsync(p => p.Id == bProjectId);

            Assert.Null(found);
        }
    }

    [Fact]
    public async Task Update_ProjectFromAnotherTenant_AffectsNothing()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        Guid bProjectId;
        await using (var ctx = ContextFor(tenantB))
        {
            var project = new Project("B-Original");
            ctx.Projects.Add(project);
            await ctx.SaveChangesAsync();
            bProjectId = project.Id;
        }

        // The query filter applies to ExecuteUpdate too: as tenant A, zero rows match.
        await using (var ctx = ContextFor(tenantA))
        {
            var affected = await ctx.Projects
                .Where(p => p.Id == bProjectId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, "hacked-by-A"));

            Assert.Equal(0, affected);
        }

        // Tenant B's data is untouched.
        await using (var ctx = ContextFor(tenantB))
        {
            var project = await ctx.Projects.FirstAsync(p => p.Id == bProjectId);

            Assert.Equal("B-Original", project.Name);
        }
    }

    [Fact]
    public async Task Delete_TaskFromAnotherTenant_AffectsNothing()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        Guid bTaskId;
        await using (var ctx = ContextFor(tenantB))
        {
            var project = new Project("B-Project");
            ctx.Projects.Add(project);
            await ctx.SaveChangesAsync();

            var task = new TaskItem(project.Id, "B-Task");
            ctx.Tasks.Add(task);
            await ctx.SaveChangesAsync();
            bTaskId = task.Id;
        }

        await using (var ctx = ContextFor(tenantA))
        {
            var affected = await ctx.Tasks
                .Where(t => t.Id == bTaskId)
                .ExecuteDeleteAsync();

            Assert.Equal(0, affected);
        }

        await using (var ctx = ContextFor(tenantB))
        {
            var stillThere = await ctx.Tasks.AnyAsync(t => t.Id == bTaskId);

            Assert.True(stillThere);
        }
    }

    [Fact]
    public async Task Insert_AsTenantA_ForcesTenantIdFromContextAndIgnoresCallerValue()
    {
        var tenantA = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();

        Guid projectId;
        await using (var ctx = ContextFor(tenantA))
        {
            // The caller tries to inject a different tenant; the interceptor must win.
            var project = new Project("A-Project") { TenantId = otherTenant };
            ctx.Projects.Add(project);
            await ctx.SaveChangesAsync();

            projectId = project.Id;
            Assert.Equal(tenantA, project.TenantId);
        }

        // The row is readable as tenant A, and invisible to the injected tenant.
        await using (var ctx = ContextFor(tenantA))
        {
            Assert.NotNull(await ctx.Projects.FirstOrDefaultAsync(p => p.Id == projectId));
        }

        await using (var ctx = ContextFor(otherTenant))
        {
            Assert.Null(await ctx.Projects.FirstOrDefaultAsync(p => p.Id == projectId));
        }
    }

    [Fact]
    public async Task ChangeTenantId_OnExistingProject_Throws()
    {
        var tenantA = Guid.NewGuid();

        await using var ctx = ContextFor(tenantA);

        var project = new Project("A-Project");
        ctx.Projects.Add(project);
        await ctx.SaveChangesAsync();

        // Moving an existing row to another tenant is never allowed.
        project.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.SaveChangesAsync());
    }
}
