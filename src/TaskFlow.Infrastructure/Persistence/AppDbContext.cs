using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;
using TaskFlow.Infrastructure.Identity;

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
///
/// <para>
/// It also hosts the ASP.NET Core Identity tables (via <see cref="IdentityDbContext{TUser,TRole,TKey}"/>).
/// Identity users and refresh tokens are not tenant-owned — a user can belong to
/// several tenants — so they carry no query filter.
/// </para>
/// </summary>
public class AppDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IAppDbContext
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

    /// <summary>Persisted refresh tokens (hashed) for token rotation. Not tenant-owned.</summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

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

            // The PK stays unique but non-clustered; the unique
            // (TenantId, UserId) index doubles as the clustered index, since a
            // membership is always looked up within a tenant.
            b.HasKey(m => m.Id).IsClustered(false);
            b.HasIndex(m => new { m.TenantId, m.UserId }).IsUnique().IsClustered();

            // FK to the Identity user. No navigation on the domain side (the Domain
            // stays Identity-free); deleting a user removes their memberships.
            b.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasQueryFilter(m => m.TenantId == CurrentTenantId);
        });

        // ---- Project ----
        modelBuilder.Entity<Project>(b =>
        {
            b.Property(p => p.TenantId).IsRequired();
            b.Property(p => p.Name).IsRequired().HasMaxLength(200);
            b.Property(p => p.Description).HasMaxLength(2000);

            // Cluster physically by tenant: every query filters on TenantId, so
            // a tenant's rows sit together on disk. The PK is non-clustered.
            b.HasKey(p => p.Id).IsClustered(false);
            b.HasIndex(p => new { p.TenantId, p.Id }).IsClustered();

            // Supports "list/filter a tenant's projects by status".
            b.HasIndex(p => new { p.TenantId, p.Status });

            b.HasQueryFilter(p => p.TenantId == CurrentTenantId);
        });

        // ---- TaskItem ----
        modelBuilder.Entity<TaskItem>(b =>
        {
            b.Property(t => t.TenantId).IsRequired();
            b.Property(t => t.ProjectId).IsRequired();
            b.Property(t => t.Title).IsRequired().HasMaxLength(300);
            b.Property(t => t.Description).HasMaxLength(4000);

            // Cluster by tenant then project: a project's tasks sit together,
            // which is the dominant "list tasks in a project" access pattern.
            b.HasKey(t => t.Id).IsClustered(false);
            b.HasIndex(t => new { t.TenantId, t.ProjectId, t.Id }).IsClustered();

            // A due date is a calendar day: map DateOnly to SQL `date` (no time zone).
            b.Property(t => t.DueDate).HasColumnType("date");

            // Common per-tenant filters for task lists / boards.
            b.HasIndex(t => new { t.TenantId, t.Status });
            b.HasIndex(t => new { t.TenantId, t.AssigneeUserId })
                .HasFilter("[AssigneeUserId] IS NOT NULL");
            // Backs upcoming / overdue queries; only dated tasks need indexing.
            b.HasIndex(t => new { t.TenantId, t.DueDate })
                .HasFilter("[DueDate] IS NOT NULL");

            // FK to Project; deleting a project removes its tasks. The index on
            // ProjectId alone backs the cascade/FK lookup, since the clustered
            // index leads with TenantId and can't seek ProjectId on its own.
            b.HasOne<Project>()
                .WithMany()
                .HasForeignKey(t => t.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(t => t.ProjectId);

            b.HasQueryFilter(t => t.TenantId == CurrentTenantId);
        });

        // ---- RefreshToken (auth; not tenant-owned, so no query filter) ----
        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.HasKey(r => r.Id);

            b.Property(r => r.TokenHash).IsRequired().HasMaxLength(200);
            b.Property(r => r.ReplacedByTokenHash).HasMaxLength(200);

            // Lookup is by the token hash; it must be unique.
            b.HasIndex(r => r.TokenHash).IsUnique();
            // Revoke-all / listing a user's tokens.
            b.HasIndex(r => r.UserId);

            b.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
