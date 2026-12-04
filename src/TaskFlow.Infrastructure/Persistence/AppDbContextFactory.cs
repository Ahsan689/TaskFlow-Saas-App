using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.Infrastructure.Persistence;

/// <summary>
/// Lets the EF Core command-line tools (<c>dotnet ef</c>) build an
/// <see cref="AppDbContext"/> at design time — for <c>migrations add</c> and
/// <c>database update</c> — without starting the web host.
///
/// <para>
/// <c>migrations add</c> only needs the model, so the connection string can be a
/// placeholder. <c>database update</c> needs a real one: set it via the
/// <c>ConnectionStrings__Default</c> environment variable before running.
/// </para>
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Server=localhost,1433;Database=TaskFlow;User Id=sa;Password=placeholder;Encrypt=False;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        // At design time there is no request, so there is no current tenant.
        return new AppDbContext(options, new DesignTimeTenantContext());
    }

    /// <summary>A tenant context with no tenant, used only by the EF tools.</summary>
    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public Guid? TenantId => null;
        public Guid? UserId => null;
    }
}
