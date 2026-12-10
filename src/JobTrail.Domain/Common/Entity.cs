namespace JobTrail.Domain.Common;

/// <summary>Base class for entities with a time-ordered GUID identity.</summary>
public abstract class Entity
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
}
