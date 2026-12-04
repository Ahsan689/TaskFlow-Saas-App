namespace TaskFlow.Domain.Common;

/// <summary>
/// Entities that track when they were created and last updated.
/// These timestamps are stamped automatically by a SaveChanges interceptor in
/// the persistence layer, so application code does not set them by hand.
/// Stored in UTC.
/// </summary>
public interface IAuditableEntity
{
    DateTime CreatedAtUtc { get; set; }
    DateTime UpdatedAtUtc { get; set; }
}
