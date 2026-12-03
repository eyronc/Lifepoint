using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

public sealed class Specialty : Entity
{
    private Specialty() { }

    public Specialty(string name)
    {
        Rename(name);
    }

    public string Name { get; private set; } = null!;

    /// <summary>Inactive specialties stay on existing doctors but can't be given to new ones.</summary>
    public bool IsActive { get; private set; } = true;

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
