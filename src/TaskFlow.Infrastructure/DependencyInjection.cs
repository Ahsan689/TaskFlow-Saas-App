using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Infrastructure.Persistence;
using TaskFlow.Infrastructure.Persistence.Interceptors;

namespace TaskFlow.Infrastructure;

/// <summary>
/// Registers the Infrastructure layer's services. Called from the API (the
/// composition root). Expects <c>ITenantContext</c> to be registered by the
/// caller — it is request-scoped and depends on the web layer.
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "Default";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // System clock; tests substitute a fixed TimeProvider.
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<TenancySaveChangesInterceptor>();

        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                // Survive transient cloud-SQL faults (failovers, throttling) by
                // retrying idempotent failures instead of surfacing them.
                // NOTE: with a retrying execution strategy, any manual
                // transaction must be wrapped in strategy.ExecuteAsync(...).
                sql.EnableRetryOnFailure();
                sql.CommandTimeout(30);
            });
            options.AddInterceptors(
                serviceProvider.GetRequiredService<TenancySaveChangesInterceptor>());
        });

        // Expose the context to the Application layer through its port. Same
        // scoped instance as AppDbContext, so there is one unit of work per request.
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        return services;
    }
}
