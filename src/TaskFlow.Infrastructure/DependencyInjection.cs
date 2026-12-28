using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Members;
using TaskFlow.Infrastructure.Identity;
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

        // ASP.NET Core Identity: user store, password hashing, and lockout. Token
        // issuing (JWT) and sign-in are added in the auth step; this registers the
        // store and policies the user management builds on.
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // Reasonable password policy; tune later if needed.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;

                // Lock out after repeated failures (security checklist).
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        // JWT settings (signing key from user-secrets/env) + the auth services.
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();

        // Member management orchestrates Identity (creating users) and the database,
        // so it lives here alongside AuthService rather than in the Application layer.
        services.AddScoped<IMemberService, MemberService>();

        return services;
    }
}
