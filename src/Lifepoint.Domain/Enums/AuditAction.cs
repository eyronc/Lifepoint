namespace Lifepoint.Domain.Enums;

public enum AuditAction
{
    Create,
    Update,
    Delete,

    /// <summary>Someone other than the patient opened their health record (chart, desk record, prescription).</summary>
    Read,
}
