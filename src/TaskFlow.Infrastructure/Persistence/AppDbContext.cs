using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;

namespace TaskFlow.Infrastructure.Persistence;

/// <summary>
/// The application's EF Core database context.
///
/// <para>
/// Every tenant-owned entity has a <b>global query filter</b> scoping it to the
/// current tenant (<see cref="CurrentTenantId"/>). The filter references a
/// property on this context instance, so EF Core re-evaluates it per query rather
/// than baking a value into the cached model. When there is no current tenant,
/// <see cref="CurrentTenantId"/> is <see cref="Guid.Empty"/>, so tenant-scoped
/// queries return nothing — a safe default.
/// </para>
///
/// <para>
/// The <see cref="Tenant"/> entity is intentionally <i>not</i> filtered: it is the
/// tenant, not tenant-owned.
/// </para>
/// </summary>
public class AppDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    /// <summary>
    /// The tenant used by the global query filters. <see cref="Guid.Empty"/> when
    /// there is no authenticated tenant, which makes tenant-scoped queries return
    /// no rows.
    /// </summary>
    public Guid CurrentTenantId => _tenantContext.TenantId ?? Guid.Empty;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---- Tenant (root; not tenant-owned, so no query filter) ----
        modelBuilder.Entity<Tenant>(b =>
        {
            b.Property(t => t.Name).IsRequired().HasMaxLength(200);
        });

        // ---- Membership ----
        modelBuilder.Entity<Membership>(b =>
        {
            b.Property(m => m.TenantId).IsRequired();
            b.Property(m => m.UserId).IsRequired();
            // A user has at most one membership per tenant.
            b.HasIndex(m => new { m.TenantId, m.UserId }).IsUnique();
            b.HasQueryFilter(m => m.TenantId == CurrentTenantId);
        });

        // ---- Project ----
        modelBuilder.Entity<Project>(b =>
        {
            b.Property(p => p.TenantId).IsRequired();
            b.Property(p => p.Name).IsRequired().HasMaxLength(200);
            b.Property(p => p.Description).HasMaxLength(2000);
            b.HasIndex(p => p.TenantId);
            b.HasQueryFilter(p => p.TenantId == CurrentTenantId);
        });

        // ---- TaskItem ----
        modelBuilder.Entity<TaskItem>(b =>
        {
            b.Property(t => t.TenantId).IsRequired();
            b.Property(t => t.ProjectId).IsRequired();
            b.Property(t => t.Title).IsRequired().HasMaxLength(300);
            b.Property(t => t.Description).HasMaxLength(4000);
            b.HasIndex(t => new { t.TenantId, t.ProjectId });
            // FK to Project; deleting a project removes its tasks.
            b.HasOne<Project>()
                .WithMany()
                .HasForeignKey(t => t.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(t => t.TenantId == CurrentTenantId);
        });
    }
}
