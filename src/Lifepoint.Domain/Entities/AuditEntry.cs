using Lifepoint.Domain.Enums;

namespace Lifepoint.Domain.Entities;

/// <summary>Append-only record of who changed or read which patient record, and how.</summary>
public sealed class AuditEntry
{
    private AuditEntry() { }

    public AuditEntry(Guid? userId, AuditAction action, string entityName, string entityId, string? changedProperties, DateTimeOffset at)
    {
        UserId = userId;
        Action = action;
        EntityName = entityName;
        EntityId = entityId;
        ChangedProperties = changedProperties;
        At = at;
    }

    public long Id { get; private set; }
    public Guid? UserId { get; private set; }
    public AuditAction Action { get; private set; }
    public string EntityName { get; private set; } = null!;
    public string EntityId { get; private set; } = null!;

    /// <summary>Comma-separated names of the changed (or, for reads, the shown) properties. Never values: values may be PHI.</summary>
    public string? ChangedProperties { get; private set; }
    public DateTimeOffset At { get; private set; }
}
