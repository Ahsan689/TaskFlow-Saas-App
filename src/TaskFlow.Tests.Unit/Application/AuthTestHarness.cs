using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Infrastructure.Identity;
using TaskFlow.Infrastructure.Persistence;
using TaskFlow.Infrastructure.Persistence.Interceptors;
using TaskFlow.Tests.Unit.Infrastructure;

namespace TaskFlow.Tests.Unit.Application;

/// <summary>
/// Spins up a minimal real DI container for auth tests: a real
/// <see cref="UserManager{TUser}"/> (password hashing, lockout) backed by the EF
/// Core in-memory provider, plus the real <see cref="TokenService"/> and
/// <see cref="AuthService"/>. This exercises the actual Identity pipeline without
/// SQL Server or Docker.
/// </summary>
internal sealed class AuthTestHarness : IDisposable
{
    public FakeTenantContext TenantContext { get; } = new();
    public TestTimeProvider Clock { get; }
    public ServiceProvider Provider { get; }

    public IAuthService Auth => Provider.GetRequiredService<IAuthService>();
    public AppDbContext Db => Provider.GetRequiredService<AppDbContext>();
    public ITokenService Tokens => Provider.GetRequiredService<ITokenService>();
    public UserManager<ApplicationUser> Users => Provider.GetRequiredService<UserManager<ApplicationUser>>();

    public AuthTestHarness(DateTimeOffset? now = null)
    {
        Clock = new TestTimeProvider(now ?? new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<ITenantContext>(TenantContext);

        services.AddScoped<TenancySaveChangesInterceptor>();
        var dbName = $"auth-{Guid.NewGuid()}";
        services.AddDbContext<AppDbContext>((sp, options) =>
            options.UseInMemoryDatabase(dbName)
                // The in-memory provider does not support transactions; silence the
                // warning so AuthService's sign-up transaction is a no-op here. Real
                // atomicity is exercised against SQL Server.
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .AddInterceptors(sp.GetRequiredService<TenancySaveChangesInterceptor>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        var jwt = Options.Create(new JwtSettings
        {
            Issuer = "taskflow-test",
            Audience = "taskflow-test",
            SigningKey = "super-secret-test-signing-key-which-is-long-enough-123",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });
        services.AddSingleton<ITokenService>(sp => new TokenService(jwt, Clock));
        services.AddScoped<IAuthService, AuthService>();

        Provider = services.BuildServiceProvider();
    }

    public void Dispose() => Provider.Dispose();
}
