using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Infrastructure.Persistence;
using TaskFlow.Infrastructure.Persistence.Interceptors;
using Testcontainers.MsSql;
using Xunit;

namespace TaskFlow.Tests.Integration.Fixtures;

/// <summary>
/// Spins up a real SQL Server 2022 in a container for the lifetime of a test
/// class, applies the EF Core migrations once, and hands out
/// <see cref="AppDbContext"/> instances wired exactly like production
/// (tenancy/audit interceptor included) but with a test-controlled tenant.
///
/// <para>
/// Requires a running Docker daemon. These tests exercise the tenant-isolation
/// guarantees against the actual database engine, where the in-memory provider
/// used by the unit tests cannot — real query-filter SQL, real constraints,
/// and a real applied migration.
/// </para>
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder().Build();

    /// <summary>Connection string to the migrated <c>TaskFlow</c> database.</summary>
    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // The container's default connection string targets the master database;
        // point it at a dedicated TaskFlow database, which Migrate() will create.
        ConnectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "TaskFlow",
        }.ConnectionString;

        // Apply InitialCreate (and any later migrations) to the fresh database.
        // Migrations run as raw SQL, so no tenant context is needed here.
        await using var context = CreateContext(new TestTenantContext());
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>
    /// Builds an <see cref="AppDbContext"/> for the given tenant context, with the
    /// same tenancy/audit interceptor and query filters as the running app. Each
    /// call returns a fresh context (its own change tracker), so a test can model
    /// separate requests — e.g. "as tenant A" then "as tenant B".
    /// </summary>
    public AppDbContext CreateContext(
        ITenantContext tenantContext,
        TimeProvider? timeProvider = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString)
            .AddInterceptors(new TenancySaveChangesInterceptor(
                tenantContext, timeProvider ?? TimeProvider.System))
            .Options;

        return new AppDbContext(options, tenantContext);
    }
}
