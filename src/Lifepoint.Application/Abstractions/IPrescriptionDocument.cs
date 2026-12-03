namespace Lifepoint.Application.Abstractions;

/// <summary>Everything printed on an official prescription. Dates are already formatted in clinic time.</summary>
public sealed record PrescriptionDocumentData(
    string PrescriptionNumber,
    string IssuedOn,
    string VisitOn,
    string VisitType,
    string DoctorName,
    string DoctorSpecialty,
    string DoctorLicense,
    string PatientName,
    string PatientDateOfBirth,
    IReadOnlyList<PrescriptionDocumentItem> Items);

public sealed record PrescriptionDocumentItem(string Drug, string Dosage, string Frequency, string Duration, string? Instructions);

/// <summary>Renders the official prescription PDF.</summary>
public interface IPrescriptionDocument
{
    byte[] Render(PrescriptionDocumentData data);
}
