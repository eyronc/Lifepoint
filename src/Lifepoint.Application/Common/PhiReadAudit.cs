using Lifepoint.Application.Abstractions;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;

namespace Lifepoint.Application.Common;

/// <summary>
/// Records in <c>AuditTrail</c> that clinic staff opened a patient's health information: a doctor's chart, the front
/// desk's patient record, or a printed prescription. Writes are audited separately by the AuditInterceptor.
/// Patients reading their own data, and lists that show only names and dates (calendars, search), are not logged.
/// </summary>
public sealed class PhiReadAudit(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock)
{
    public const string Patient = nameof(PatientProfile);
    public const string Prescription = nameof(Domain.Entities.Prescription);

    public const string ChartFields = "FullName,DateOfBirth,PhoneNumber,MedicalHistory,ClinicalNotes,Prescriptions";
    public const string DeskRecordFields = "FullName,DateOfBirth,PhoneNumber,MedicalHistory,Appointments";
    public const string PrescriptionFields = "Items,PatientName,DateOfBirth";

    /// <summary>Saves the read entry straight away, so it is kept even if showing the data fails afterwards.</summary>
    public async Task RecordAsync(string entityName, Guid entityId, string fields, CancellationToken ct)
    {
        db.AuditTrail.Add(new AuditEntry(currentUser.UserId, AuditAction.Read, entityName, entityId.ToString(), fields, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
    }
}
