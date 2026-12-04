namespace TaskFlow.Domain.Enums;

/// <summary>
/// A user's role within a tenant. Values are ordered by privilege (ascending),
/// so higher numbers mean more access. Keep the explicit numbers stable: they
/// are what gets stored in the database.
/// </summary>
public enum TenantRole
{
    Viewer = 0,
    Member = 1,
    Admin = 2,
    Owner = 3
}
