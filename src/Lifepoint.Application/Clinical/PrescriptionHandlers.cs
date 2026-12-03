using System.Globalization;
using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Booking;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Enums;
using Lifepoint.Shared.Clinical;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Clinical;

/// <summary>The signed-in patient's own visit: the plan and prescription once the visit is completed.</summary>
public sealed record GetMyVisitSummaryQuery(Guid AppointmentId) : IRequest<VisitSummaryDto>;

public sealed record PrescriptionPdf(byte[] Content, string FileName);

/// <summary>
/// The official PDF for a completed visit's prescription. Only that visit's patient or doctor may download it;
/// anyone else gets "not found".
/// </summary>
public sealed record GetPrescriptionPdfQuery(Guid AppointmentId) : IRequest<PrescriptionPdf>;

internal sealed class PrescriptionHandlers(
    IApplicationDbContext db, ICurrentUser currentUser, IPrescriptionDocument document, ClinicTime clinic, PhiReadAudit phiAudit) :
    IRequestHandler<GetMyVisitSummaryQuery, VisitSummaryDto>,
    IRequestHandler<GetPrescriptionPdfQuery, PrescriptionPdf>
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-US");

    public async Task<VisitSummaryDto> Handle(GetMyVisitSummaryQuery query, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Sign in as a patient.");
        var appointment = await db.Appointments.AsNoTracking()
            .Where(a => a.Id == query.AppointmentId && a.Patient!.UserId == userId)
            .SelectDto()
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Appointment", query.AppointmentId);

        if (appointment.Status != Shared.Booking.VisitStatus.Completed)
            return new VisitSummaryDto(appointment, null, null);

        var plan = await db.ClinicalNotes.AsNoTracking().Where(n => n.AppointmentId == appointment.Id).Select(n => n.Plan).FirstOrDefaultAsync(ct);
        return new VisitSummaryDto(appointment, plan, await ClinicalQueries.PrescriptionAsync(db, appointment.Id, ct));
    }

    public async Task<PrescriptionPdf> Handle(GetPrescriptionPdfQuery query, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Sign in first.");
        var visit = await db.Appointments.AsNoTracking()
            .Where(a => a.Id == query.AppointmentId && a.Status == AppointmentStatus.Completed
                        && (a.Patient!.UserId == userId || a.Doctor!.UserId == userId))
            .Select(a => new
            {
                a.Id,
                a.StartsAt,
                a.Type,
                DoctorName = a.Doctor!.FullName,
                Specialty = a.Doctor.Specialty!.Name,
                a.Doctor.LicenseNumber,
                PatientName = a.Patient!.FullName,
                PatientUserId = a.Patient.UserId,
                a.Patient.DateOfBirth,
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Prescription", query.AppointmentId);

        var prescription = await ClinicalQueries.PrescriptionAsync(db, visit.Id, ct)
            ?? throw new NotFoundException("Prescription", query.AppointmentId);

        if (visit.PatientUserId != userId) // the prescribing doctor printing it; a patient's own downloads aren't logged
            await phiAudit.RecordAsync(PhiReadAudit.Prescription, prescription.Id, PhiReadAudit.PrescriptionFields, ct);

        var number = $"RX-{prescription.Id.ToString("N")[..12].ToUpperInvariant()}";
        var pdf = document.Render(new PrescriptionDocumentData(
            number,
            clinic.ToLocal(prescription.IssuedAt).ToString("MMMM d, yyyy h:mm tt", Culture),
            clinic.ToLocal(visit.StartsAt).ToString("MMMM d, yyyy h:mm tt", Culture),
            visit.Type == AppointmentType.Telemedicine ? "Video consultation" : "In-clinic consultation",
            visit.DoctorName,
            visit.Specialty,
            visit.LicenseNumber,
            visit.PatientName,
            visit.DateOfBirth.ToString("MMMM d, yyyy", Culture),
            prescription.Items.Select(i => new PrescriptionDocumentItem(i.Drug, i.Dosage, i.Frequency, i.Duration, i.Instructions)).ToList()));

        return new PrescriptionPdf(pdf, $"lifepoint-prescription-{number}.pdf");
    }
}
