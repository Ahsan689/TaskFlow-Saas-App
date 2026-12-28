using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Features.Members;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using TaskFlow.Domain.Plans;
using TaskFlow.Infrastructure.Persistence;

namespace TaskFlow.Infrastructure.Identity;

/// <inheritdoc cref="IMemberService"/>
/// <remarks>
/// Lives in Infrastructure because it orchestrates Identity (<see cref="UserManager{TUser}"/>)
/// and the database directly, like <see cref="AuthService"/>. It depends on the
/// concrete <see cref="AppDbContext"/> (not the Application port) so it can use a
/// transaction to create a user and their membership atomically.
///
/// <para>
/// All membership reads go through the tenant global query filter, so they are
/// scoped to the current tenant automatically. A member of another tenant is not
/// found here, which the controller turns into a 404 (never a 403) so existence is
/// not leaked.
/// </para>
/// </remarks>
public sealed class MemberService : IMemberService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<MemberService> _logger;

    public MemberService(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        ITenantContext tenant,
        ILogger<MemberService> logger)
    {
        _userManager = userManager;
        _db = db;
        _tenant = tenant;
        _logger = logger;
    }

    public async Task<IReadOnlyList<MemberDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        // Query-filtered: the current tenant's memberships only.
        var memberships = await _db.Memberships.ToListAsync(cancellationToken);

        // Users are not tenant-owned (a user can belong to several tenants), so look
        // them up by id to attach email/display name.
        var userIds = memberships.Select(m => m.UserId).ToList();
        var usersById = await _userManager.Users
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        return memberships
            .Select(m => ToDto(m, usersById.GetValueOrDefault(m.UserId)))
            .OrderBy(m => m.Email, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<AddMemberResult> AddAsync(
        AddMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        // Defense in depth: the boundary validator already restricts the role, but a
        // non-HTTP caller could reach the service directly.
        if (!MemberRoles.IsAssignable(request.Role))
        {
            throw new DomainException("Members can only be added as Viewer, Member, or Admin.");
        }

        var tenant = await LoadCurrentTenantAsync(cancellationToken);

        // Enforce the plan's user limit in the Application layer (never only in the
        // UI). The count runs through the global query filter, so it is the current
        // tenant's members only.
        var max = PlanLimits.MaxUsers(tenant.Plan);
        var existing = await _db.Memberships.CountAsync(cancellationToken);
        if (existing >= max)
        {
            throw new DomainException(
                $"Your current plan allows at most {max} members. Upgrade to add more.");
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            DisplayName = request.DisplayName
        };

        // Creating the user and their membership must both succeed or neither: wrap
        // them in one transaction. A retrying execution strategy requires the
        // transaction to run inside strategy.ExecuteAsync.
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
                return AddMemberResult.Fail(
                    emailTaken ? MemberError.EmailInUse : MemberError.WeakPassword,
                    created.Errors.Select(e => e.Description).ToArray());
            }

            // TenantId is stamped by the save interceptor from the current tenant
            // context, so we never set it here.
            var membership = new Membership(user.Id, request.Role);
            _db.Memberships.Add(membership);
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Added member {UserId} to tenant {TenantId} as {Role}",
                user.Id, tenant.Id, request.Role);

            return AddMemberResult.Success(ToDto(membership, user));
        });
    }

    public async Task<MemberDto?> ChangeRoleAsync(
        Guid userId,
        UpdateMemberRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!MemberRoles.IsAssignable(request.Role))
        {
            throw new DomainException("A member's role can only be set to Viewer, Member, or Admin.");
        }

        // Query-filtered to the current tenant: a member of another tenant is not
        // found, and the API returns 404.
        var membership = await _db.Memberships
            .FirstOrDefaultAsync(m => m.UserId == userId, cancellationToken);

        if (membership is null)
        {
            return null;
        }

        GuardOwnerAndSelf(
            membership,
            ownerMessage: "The owner's role cannot be changed.",
            selfMessage: "You cannot change your own role.");

        membership.ChangeRole(request.Role);
        await _db.SaveChangesAsync(cancellationToken);

        var user = await _userManager.FindByIdAsync(userId.ToString());
        return ToDto(membership, user);
    }

    public async Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var membership = await _db.Memberships
            .FirstOrDefaultAsync(m => m.UserId == userId, cancellationToken);

        if (membership is null)
        {
            return false;
        }

        GuardOwnerAndSelf(
            membership,
            ownerMessage: "The owner cannot be removed.",
            selfMessage: "You cannot remove yourself.");

        // Remove only the membership (this tenant's link to the user). The Identity
        // user row is left intact, because the same user may belong to other tenants.
        _db.Memberships.Remove(membership);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Removed member {UserId} from tenant {TenantId}", userId, membership.TenantId);
        return true;
    }

    /// <summary>
    /// Blocks the two changes that could leave a tenant without an owner or let a
    /// caller lock themselves out: touching the Owner, or acting on oneself.
    /// </summary>
    private void GuardOwnerAndSelf(Membership membership, string ownerMessage, string selfMessage)
    {
        if (membership.Role == TenantRole.Owner)
        {
            throw new DomainException(ownerMessage);
        }

        if (membership.UserId == _tenant.UserId)
        {
            throw new DomainException(selfMessage);
        }
    }

    private static MemberDto ToDto(Membership membership, ApplicationUser? user) => new(
        membership.UserId,
        user?.Email ?? string.Empty,
        user?.DisplayName,
        membership.Role.ToString());

    /// <summary>
    /// Loads the current tenant (not query-filtered, since a tenant is not
    /// tenant-owned). Fails closed if there is no authenticated tenant — a
    /// tenant-scoped operation must never run without one.
    /// </summary>
    private async Task<Tenant> LoadCurrentTenantAsync(CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId
            ?? throw new InvalidOperationException(
                "A tenant-scoped operation was attempted without an authenticated tenant.");

        return await _db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The current tenant '{tenantId}' no longer exists.");
    }
}
