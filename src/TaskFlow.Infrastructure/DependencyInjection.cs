using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
            options.UseSqlServer(connectionString);
            options.AddInterceptors(
                serviceProvider.GetRequiredService<TenancySaveChangesInterceptor>());
        });

        return services;
    }
}
