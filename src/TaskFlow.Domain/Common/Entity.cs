namespace TaskFlow.Domain.Common;

/// <summary>
/// Base class for all persisted entities. Gives every entity a globally unique
/// identifier. We generate the <see cref="Id"/> in the domain (not the database)
/// so a new entity has a stable identity before it is ever saved.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();

    protected Entity()
    {
    }
}
