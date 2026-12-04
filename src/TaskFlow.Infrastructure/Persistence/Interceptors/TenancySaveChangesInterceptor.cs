using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Common;

namespace TaskFlow.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Enforces tenancy and audit rules on every save (CLAUDE.md multi-tenancy rule 4):
///
/// <list type="bullet">
///   <item>On insert of a tenant-owned entity, sets <c>TenantId</c> from the
///   current tenant context. When there is no current tenant (e.g. signup or a
///   webhook), the caller must have set <c>TenantId</c> explicitly, otherwise the
///   save fails closed.</item>
///   <item>On update, rejects any change to <c>TenantId</c> — a tenant's data can
///   never be moved to another tenant.</item>
///   <item>Stamps <c>CreatedAtUtc</c>/<c>UpdatedAtUtc</c> on auditable entities and
///   prevents <c>CreatedAtUtc</c> from being rewritten.</item>
/// </list>
///
/// Because the current tenant is forced onto every inserted entity, a task and
/// its parent project always receive the same <c>TenantId</c> in the normal
/// authenticated path, which keeps the denormalized <c>TenantId</c> consistent.
/// </summary>
public sealed class TenancySaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ITenantContext _tenantContext;
    private readonly TimeProvider _timeProvider;

    public TenancySaveChangesInterceptor(ITenantContext tenantContext, TimeProvider timeProvider)
    {
        _tenantContext = tenantContext;
        _timeProvider = timeProvider;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyTenancyAndAudit(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyTenancyAndAudit(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyTenancyAndAudit(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var currentTenantId = _tenantContext.TenantId;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            StampAuditFields(entry, nowUtc);
            ApplyTenantId(entry, currentTenantId);
        }
    }

    private static void StampAuditFields(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry,
        DateTime nowUtc)
    {
        if (entry.Entity is not IAuditableEntity auditable)
        {
            return;
        }

        if (entry.State == EntityState.Added)
        {
            auditable.CreatedAtUtc = nowUtc;
            auditable.UpdatedAtUtc = nowUtc;
        }
        else // Modified
        {
            auditable.UpdatedAtUtc = nowUtc;
            // Never let an update rewrite the creation timestamp.
            entry.Property(nameof(IAuditableEntity.CreatedAtUtc)).IsModified = false;
        }
    }

    private static void ApplyTenantId(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry,
        Guid? currentTenantId)
    {
        if (entry.Entity is not ITenantEntity tenantEntity)
        {
            return;
        }

        if (entry.State == EntityState.Added)
        {
            if (currentTenantId.HasValue)
            {
                // Authenticated path: the tenant always comes from the token,
                // overriding anything the caller may have set.
                tenantEntity.TenantId = currentTenantId.Value;
            }
            else if (tenantEntity.TenantId == Guid.Empty)
            {
                // No ambient tenant and none set explicitly: refuse to persist
                // orphaned tenant data.
                throw new InvalidOperationException(
                    $"Cannot insert {entry.Entity.GetType().Name}: no TenantId was set " +
                    "and there is no current tenant context.");
            }
        }
        else // Modified
        {
            var property = entry.Property(nameof(ITenantEntity.TenantId));
            if (!Equals(property.OriginalValue, property.CurrentValue))
            {
                throw new InvalidOperationException(
                    $"Changing TenantId on an existing {entry.Entity.GetType().Name} is not allowed.");
            }
        }
    }
}
