using Microsoft.Extensions.Diagnostics.HealthChecks;
using TaskFlow.Api.HealthChecks;
using TaskFlow.Tests.Integration.Fixtures;
using Xunit;

namespace TaskFlow.Tests.Integration.Api;

/// <summary>
/// Drives the readiness health check against the real SQL Server container: when
/// the database is reachable it must report <see cref="HealthStatus.Healthy"/>.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class DatabaseHealthCheckTests
{
    private readonly SqlServerFixture _fixture;

    public DatabaseHealthCheckTests(SqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CheckHealthAsync_WhenDatabaseReachable_ReturnsHealthy()
    {
        await using var context = _fixture.CreateContext(new TestTenantContext());
        var check = new DatabaseHealthCheck(context);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }
}
