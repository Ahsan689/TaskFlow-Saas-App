using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;
using TaskFlow.Infrastructure.Persistence;
using TaskFlow.Infrastructure.Persistence.Interceptors;
using Xunit;

namespace TaskFlow.Tests.Unit.Infrastructure;

/// <summary>
/// Behavioral tests for the tenancy/audit interceptor and the global query
/// filters, using the EF Core in-memory provider. These exercise the C# logic;
/// database-level guarantees (constraints, real SQL isolation) are covered by the
/// integration tests against SQL Server.
/// </summary>
public class AppDbContextTenancyTests
{
    private static readonly DateTimeOffset DefaultNow =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static AppDbContext BuildContext(
        ITenantContext tenantContext,
        TimeProvider? timeProvider = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"tenancy-{Guid.NewGuid()}")
            .AddInterceptors(new TenancySaveChangesInterceptor(
                tenantContext, timeProvider ?? new TestTimeProvider(DefaultNow)))
            .Options;

        return new AppDbContext(options, tenantContext);
    }

    [Fact]
    public void SaveChanges_OnInsert_SetsTenantIdFromContext()
    {
        var tenantId = Guid.NewGuid();
        using var context = BuildContext(new FakeTenantContext { TenantId = tenantId });

        var project = new Project("Website");
        context.Projects.Add(project);
        context.SaveChanges();

        Assert.Equal(tenantId, project.TenantId);
    }

    [Fact]
    public void SaveChanges_OnInsert_OverwritesCallerSuppliedTenantId()
    {
        var tenantId = Guid.NewGuid();
        using var context = BuildContext(new FakeTenantContext { TenantId = tenantId });

        var project = new Project("Website") { TenantId = Guid.NewGuid() }; // caller tries to inject
        context.Projects.Add(project);
        context.SaveChanges();

        Assert.Equal(tenantId, project.TenantId);
    }

    [Fact]
    public void SaveChanges_OnInsert_WithNoTenantContextAndNoTenantId_Throws()
    {
        using var context = BuildContext(new FakeTenantContext()); // no current tenant

        context.Projects.Add(new Project("Orphan"));

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public void SaveChanges_OnInsert_StampsCreatedAndUpdatedTimestamps()
    {
        var clock = new TestTimeProvider(DefaultNow);
        using var context = BuildContext(new FakeTenantContext { TenantId = Guid.NewGuid() }, clock);

        var project = new Project("Website");
        context.Projects.Add(project);
        context.SaveChanges();

        Assert.Equal(DefaultNow.UtcDateTime, project.CreatedAtUtc);
        Assert.Equal(DefaultNow.UtcDateTime, project.UpdatedAtUtc);
    }

    [Fact]
    public void SaveChanges_OnUpdate_AdvancesUpdatedAtButKeepsCreatedAt()
    {
        var clock = new TestTimeProvider(DefaultNow);
        using var context = BuildContext(new FakeTenantContext { TenantId = Guid.NewGuid() }, clock);

        var project = new Project("Website");
        context.Projects.Add(project);
        context.SaveChanges();

        var later = DefaultNow.AddHours(3);
        clock.UtcNow = later;
        project.Rename("Website v2");
        context.SaveChanges();

        Assert.Equal(DefaultNow.UtcDateTime, project.CreatedAtUtc);
        Assert.Equal(later.UtcDateTime, project.UpdatedAtUtc);
    }

    [Fact]
    public void SaveChanges_OnUpdate_ChangingTenantId_Throws()
    {
        var tenantId = Guid.NewGuid();
        using var context = BuildContext(new FakeTenantContext { TenantId = tenantId });

        var project = new Project("Website");
        context.Projects.Add(project);
        context.SaveChanges();

        project.TenantId = Guid.NewGuid(); // tamper
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public void QueryFilter_ReturnsOnlyCurrentTenantsRows()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantContext = new FakeTenantContext();
        using var context = BuildContext(tenantContext);

        tenantContext.TenantId = tenantA;
        context.Projects.Add(new Project("A-project"));
        context.SaveChanges();

        tenantContext.TenantId = tenantB;
        context.Projects.Add(new Project("B-project"));
        context.SaveChanges();

        // Back in tenant A's context, only A's project is visible.
        tenantContext.TenantId = tenantA;
        var visible = context.Projects.ToList();

        Assert.Single(visible);
        Assert.Equal("A-project", visible[0].Name);
    }

    [Fact]
    public void QueryFilter_WithNoCurrentTenant_ReturnsNothing()
    {
        var tenantContext = new FakeTenantContext();
        using var context = BuildContext(tenantContext);

        tenantContext.TenantId = Guid.NewGuid();
        context.Projects.Add(new Project("Hidden"));
        context.SaveChanges();

        tenantContext.TenantId = null; // anonymous
        var visible = context.Projects.ToList();

        Assert.Empty(visible);
    }
}
