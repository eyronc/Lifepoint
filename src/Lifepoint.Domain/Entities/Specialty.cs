using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

public sealed class Specialty : Entity
{
    private Specialty() { }

    public Specialty(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }

    public string Name { get; private set; } = null!;
}
