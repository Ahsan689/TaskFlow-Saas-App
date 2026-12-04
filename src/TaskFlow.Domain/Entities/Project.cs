using TaskFlow.Domain.Common;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;

namespace TaskFlow.Domain.Entities;

/// <summary>
/// A project within a tenant. Projects group tasks. Tenant-owned, so it carries
/// a <see cref="TenantId"/> and is covered by the global query filter.
/// </summary>
public class Project : Entity, ITenantEntity, IAuditableEntity
{
    public Guid TenantId { get; set; }

    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public ProjectStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    private Project()
    {
    }

    public Project(string name, string? description = null)
    {
        Rename(name);
        Description = Normalize(description);
        Status = ProjectStatus.Active;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Project name is required.");
        }

        Name = name.Trim();
    }

    public void UpdateDescription(string? description) => Description = Normalize(description);

    public void Archive() => Status = ProjectStatus.Archived;

    public void Reactivate() => Status = ProjectStatus.Active;

    private static string? Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
