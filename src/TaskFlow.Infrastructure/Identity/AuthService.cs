using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Persistence;

namespace TaskFlow.Infrastructure.Identity;

/// <inheritdoc cref="IAuthService"/>
/// <remarks>
/// Lives in Infrastructure because it orchestrates Identity (<see cref="UserManager{TUser}"/>)
/// and the database directly. It depends on the concrete <see cref="AppDbContext"/>
/// (not the Application port) so it can use transactions for atomic sign-up.
/// </remarks>
public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _time;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        ITokenService tokenService,
        TimeProvider time,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _db = db;
        _tokenService = tokenService;
        _time = time;
        _logger = logger;
    }

    public async Task<AuthOutcome> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            DisplayName = request.DisplayName
        };

        // Sign-up writes three things (user, tenant, owner membership) that must all
        // succeed or none: wrap them in one transaction. A retrying execution
        // strategy requires the transaction to run inside strategy.ExecuteAsync.
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

            var created = await _userManager.CreateAsync(user, request.Password);
            if (!created.Succeeded)
            {
                await tx.RollbackAsync(cancellationToken);
                var emailTaken = created.Errors.Any(e =>
                    e.Code is "DuplicateUserName" or "DuplicateEmail");
                return AuthOutcome.Fail(
                    emailTaken ? AuthError.EmailInUse : AuthError.WeakPassword,
                    created.Errors.Select(e => e.Description).ToArray());
            }

            var tenant = new Tenant(request.OrganizationName, PlanType.Free);
            _db.Tenants.Add(tenant);

            // There is no ambient tenant at sign-up, so set TenantId explicitly. The
            // save interceptor permits this on insert and forbids changing it later.
            var membership = new Membership(user.Id, TenantRole.Owner) { TenantId = tenant.Id };
            _db.Memberships.Add(membership);

            PersistRefreshToken(out var refresh, user.Id, tenant.Id);

            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Registered user {UserId} and tenant {TenantId}", user.Id, tenant.Id);

            return IssueSuccess(user.Id, user.Email!, tenant.Id, TenantRole.Owner, refresh);
        });
    }

    public async Task<AuthOutcome> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            return AuthOutcome.Fail(AuthError.InvalidCredentials);
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            return AuthOutcome.Fail(AuthError.LockedOut);
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            // Counts toward lockout; a generic error avoids revealing which part was wrong.
            await _userManager.AccessFailedAsync(user);
            return AuthOutcome.Fail(AuthError.InvalidCredentials);
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        var membership = await CurrentMembershipAsync(user.Id, cancellationToken);
        if (membership is null)
        {
            return AuthOutcome.Fail(AuthError.NoTenant);
        }

        PersistRefreshToken(out var refresh, user.Id, membership.TenantId);
        await _db.SaveChangesAsync(cancellationToken);

        return IssueSuccess(user.Id, user.Email!, membership.TenantId, membership.Role, refresh);
    }

    public async Task<AuthOutcome> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        var hash = _tokenService.Hash(refreshToken);
        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);

        if (stored is null)
        {
            return AuthOutcome.Fail(AuthError.InvalidRefreshToken);
        }

        var now = _time.GetUtcNow().UtcDateTime;
        if (!stored.IsActive(now))
        {
            // A revoked (already-rotated) token being presented again suggests the
            // token was stolen and replayed: revoke all of the user's active tokens.
            if (stored.RevokedAtUtc is not null)
            {
                _logger.LogWarning(
                    "Refresh token reuse detected for user {UserId}; revoking all active tokens",
                    stored.UserId);
                await RevokeAllActiveTokensAsync(stored.UserId, now, cancellationToken);
            }

            return AuthOutcome.Fail(AuthError.InvalidRefreshToken);
        }

        var user = await _userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null)
        {
            return AuthOutcome.Fail(AuthError.InvalidRefreshToken);
        }

        var membership = await _db.Memberships
            .IgnoreQueryFilters() // no tenant context during refresh; scope is on the token
            .FirstOrDefaultAsync(
                m => m.UserId == stored.UserId && m.TenantId == stored.TenantId,
                cancellationToken);
        if (membership is null)
        {
            return AuthOutcome.Fail(AuthError.NoTenant);
        }

        // Rotate: revoke the presented token and issue a fresh one linked to it.
        stored.RevokedAtUtc = now;
        PersistRefreshToken(out var refresh, stored.UserId, stored.TenantId);
        stored.ReplacedByTokenHash = refresh.TokenHash;
        await _db.SaveChangesAsync(cancellationToken);

        return IssueSuccess(user.Id, user.Email!, stored.TenantId, membership.Role, refresh);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var hash = _tokenService.Hash(refreshToken);
        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.TokenHash == hash, cancellationToken);

        if (stored is not null && stored.RevokedAtUtc is null)
        {
            stored.RevokedAtUtc = _time.GetUtcNow().UtcDateTime;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// The membership that a login scopes the token to. A user can belong to several
    /// tenants; for now the most recently created membership wins. Uses
    /// <c>IgnoreQueryFilters</c> because there is no tenant context yet at login, so
    /// the tenant query filter would otherwise hide every membership.
    /// </summary>
    private Task<Membership?> CurrentMembershipAsync(Guid userId, CancellationToken cancellationToken) =>
        _db.Memberships
            .IgnoreQueryFilters()
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Adds a new refresh-token row (hash only) to the change tracker.</summary>
    private void PersistRefreshToken(out RefreshTokenResult refresh, Guid userId, Guid tenantId)
    {
        refresh = _tokenService.CreateRefreshToken();
        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TenantId = tenantId,
            TokenHash = refresh.TokenHash,
            CreatedAtUtc = _time.GetUtcNow().UtcDateTime,
            ExpiresAtUtc = refresh.ExpiresAtUtc
        });
    }

    private AuthOutcome IssueSuccess(
        Guid userId, string email, Guid tenantId, TenantRole role, RefreshTokenResult refresh)
    {
        var access = _tokenService.CreateAccessToken(userId, email, tenantId, role);
        return AuthOutcome.Success(
            new AuthResult(access.Token, access.ExpiresAtUtc, refresh.RawToken));
    }

    private async Task RevokeAllActiveTokensAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        var active = await _db.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.RevokedAtUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
