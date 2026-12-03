namespace Lifepoint.Application.Common;

/// <summary>
/// The requested time overlaps another visit, either the doctor's or the patient's. Raised by the slot check
/// and, for bookings that race each other, by the database's exclusion constraints. The API maps this to 409.
/// </summary>
public sealed class SlotTakenException(bool patientConflict, Exception? inner = null) : Exception(patientConflict
    ? "You already have another visit at that time."
    : "That time was just taken. Choose another slot.", inner)
{
    public bool PatientConflict { get; } = patientConflict;
}
