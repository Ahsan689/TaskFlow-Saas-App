using Microsoft.EntityFrameworkCore;
using TaskFlow.Domain.Entities;

namespace TaskFlow.Application.Common.Interfaces;

/// <summary>
/// The Application layer's view of the database. Services depend on this
/// interface, not on the concrete <c>AppDbContext</c>, so the EF Core provider
/// (SQL Server) stays in Infrastructure and services can be unit-tested against
/// the in-memory provider.
///
/// <para>
/// The global query filters that enforce tenant isolation live on the concrete
/// context, so every query through these <see cref="DbSet{TEntity}"/>s is already
/// scoped to the current tenant. <see cref="Tenants"/> is the one exception: it is
/// the tenant itself and is not tenant-filtered.
/// </para>
/// </summary>
public interface IAppDbContext
{
    DbSet<Tenant> Tenants { get; }
    DbSet<Membership> Memberships { get; }
    DbSet<Project> Projects { get; }
    DbSet<TaskItem> Tasks { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
