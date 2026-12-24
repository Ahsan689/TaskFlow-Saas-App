using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using TaskFlow.Api.Constants;
using TaskFlow.Application.Common;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Identity;

namespace TaskFlow.Api.Authentication;

/// <summary>
/// Wires JWT bearer authentication and the tenant-role authorization policies.
/// Claims are read exactly as the token issues them (<c>MapInboundClaims = false</c>),
/// so <c>sub</c>, <c>tenant_id</c>, and <c>role</c> keep their short names.
/// </summary>
public static class AuthenticationSetup
{
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
                  ?? new JwtSettings();

        // If no key is configured, use a throwaway placeholder so service wiring
        // does not throw here; the startup guard in Program.cs fails fast instead,
        // and tokens signed with the real key will simply not validate.
        var keyMaterial = string.IsNullOrWhiteSpace(jwt.SigningKey)
            ? new string('0', 32)
            : jwt.SigningKey;

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyMaterial)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = TaskFlowClaimTypes.Subject,
                    RoleClaimType = TaskFlowClaimTypes.Role
                };
            });

        return services;
    }

    public static IServiceCollection AddTenantAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(ApiPolicies.RequireViewer, AtLeast(TenantRole.Viewer));
            options.AddPolicy(ApiPolicies.RequireMember, AtLeast(TenantRole.Member));
            options.AddPolicy(ApiPolicies.RequireAdmin, AtLeast(TenantRole.Admin));
            options.AddPolicy(ApiPolicies.RequireOwner, AtLeast(TenantRole.Owner));
        });

        return services;
    }

    /// <summary>
    /// Builds a policy that requires an authenticated user whose tenant role is at
    /// least <paramref name="minimum"/>. Roles are ordered by privilege, so a
    /// higher role satisfies a lower requirement (an Owner passes "member").
    /// </summary>
    private static Action<AuthorizationPolicyBuilder> AtLeast(TenantRole minimum) => policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context =>
        {
            var value = context.User.FindFirst(TaskFlowClaimTypes.Role)?.Value;
            return Enum.TryParse<TenantRole>(value, ignoreCase: true, out var role) && role >= minimum;
        });
    };
}
