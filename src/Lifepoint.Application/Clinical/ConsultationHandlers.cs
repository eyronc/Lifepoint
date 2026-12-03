using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Booking;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Clinical;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Clinical;

/// <summary>The signed-in doctor's visits for one clinic day (default today), in time order.</summary>
public sealed record GetMyDayQuery(DateOnly? Date) : IRequest<IReadOnlyList<AppointmentDto>>;

public sealed record GetConsultationQuery(Guid AppointmentId) : IRequest<ConsultationDto>;

public sealed record StartVisitCommand(Guid AppointmentId) : IRequest<ConsultationDto>;

public sealed record SaveSoapNoteCommand(Guid AppointmentId, SaveSoapNoteRequest Request) : IRequest<ConsultationDto>;

public sealed record SavePrescriptionCommand(Guid AppointmentId, SavePrescriptionRequest Request) : IRequest<ConsultationDto>;

/// <summary>Needs an assessment and a plan. Stamps the prescription's issue date.</summary>
public sealed record CompleteVisitCommand(Guid AppointmentId) : IRequest<ConsultationDto>;

/// <summary>
/// The doctor's side of a visit. A doctor only ever sees their own visits: someone else's id is reported as not
/// found, so its existence isn't revealed.
/// </summary>
internal sealed class ConsultationHandlers(
    IApplicationDbContext db, ICurrentUser currentUser, ClinicTime clinic, TimeProvider clock, PhiReadAudit phiAudit) :
    IRequestHandler<GetMyDayQuery, IReadOnlyList<AppointmentDto>>,
    IRequestHandler<GetConsultationQuery, ConsultationDto>,
    IRequestHandler<StartVisitCommand, ConsultationDto>,
    IRequestHandler<SaveSoapNoteCommand, ConsultationDto>,
    IRequestHandler<SavePrescriptionCommand, ConsultationDto>,
    IRequestHandler<CompleteVisitCommand, ConsultationDto>
{
    public async Task<IReadOnlyList<AppointmentDto>> Handle(GetMyDayQuery query, CancellationToken ct)
    {
        var doctorId = await CurrentDoctorIdAsync(ct);
        var date = query.Date ?? clinic.Today(clock.GetUtcNow());
        var start = clinic.StartOfDay(date);
        var end = clinic.StartOfDay(date.AddDays(1));
        return await db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctorId && a.StartsAt < end && start < a.EndsAt)
            .OrderBy(a => a.StartsAt)
            .SelectDto()
            .ToListAsync(ct);
    }

    public async Task<ConsultationDto> Handle(GetConsultationQuery query, CancellationToken ct)
    {
        var consultation = await ToDtoAsync((await LoadAsync(query.AppointmentId, ct)).Id, ct);
        await phiAudit.RecordAsync(PhiReadAudit.Patient, consultation.Patient.Id, PhiReadAudit.ChartFields, ct);
        return consultation;
    }

    public async Task<ConsultationDto> Handle(StartVisitCommand command, CancellationToken ct)
    {
        var appointment = await LoadAsync(command.AppointmentId, ct);
        if (appointment.Status == AppointmentStatus.Scheduled)
            throw new DomainException(appointment.Type == AppointmentType.Telemedicine
                ? "The patient hasn't joined the waiting room yet."
                : "The patient hasn't checked in at the front desk yet.");
        appointment.Start();
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(appointment.Id, ct);
    }

    public async Task<ConsultationDto> Handle(SaveSoapNoteCommand command, CancellationToken ct)
    {
        var appointment = await LoadAsync(command.AppointmentId, ct);
        EnsureInProgress(appointment);
        var r = command.Request;

        var note = await db.ClinicalNotes.FirstOrDefaultAsync(n => n.AppointmentId == appointment.Id, ct);
        if (note is null)
            db.ClinicalNotes.Add(new ClinicalNote(appointment.Id, r.Subjective, r.Objective, r.Assessment, r.Plan));
        else
            note.Update(r.Subjective, r.Objective, r.Assessment, r.Plan);

        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(appointment.Id, ct);
    }

    public async Task<ConsultationDto> Handle(SavePrescriptionCommand command, CancellationToken ct)
    {
        var appointment = await LoadAsync(command.AppointmentId, ct);
        EnsureInProgress(appointment);
        var items = command.Request.Items
            .Select(i => (i.Drug, i.Dosage, i.Frequency, i.Duration, string.IsNullOrWhiteSpace(i.Instructions) ? null : i.Instructions))
            .ToList();

        var prescription = await db.Prescriptions.Include(p => p.Items).FirstOrDefaultAsync(p => p.AppointmentId == appointment.Id, ct);
        if (items.Count == 0)
        {
            if (prescription is not null) db.Prescriptions.Remove(prescription);
        }
        else
        {
            if (prescription is null)
            {
                prescription = new Prescription(appointment.Id, clock.GetUtcNow());
                db.Prescriptions.Add(prescription);
            }
            prescription.ReplaceItems(items);
        }

        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(appointment.Id, ct);
    }

    public async Task<ConsultationDto> Handle(CompleteVisitCommand command, CancellationToken ct)
    {
        var appointment = await LoadAsync(command.AppointmentId, ct);
        EnsureInProgress(appointment);
        var note = await db.ClinicalNotes.AsNoTracking().FirstOrDefaultAsync(n => n.AppointmentId == appointment.Id, ct);
        if (note is null || string.IsNullOrWhiteSpace(note.Assessment) || string.IsNullOrWhiteSpace(note.Plan))
            throw new DomainException("Write the assessment and the plan before completing the visit.");

        appointment.Complete();
        var prescription = await db.Prescriptions.FirstOrDefaultAsync(p => p.AppointmentId == appointment.Id, ct);
        prescription?.Issue(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(appointment.Id, ct);
    }

    private static void EnsureInProgress(Appointment appointment)
    {
        if (appointment.Status != AppointmentStatus.InProgress)
            throw new DomainException(appointment.Status == AppointmentStatus.Completed
                ? "This visit is completed; its notes and prescription are final."
                : "Start the visit first.");
    }

    private async Task<Guid> CurrentDoctorIdAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Sign in as a doctor.");
        return await db.Doctors.Where(d => d.UserId == userId).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct)
            ?? throw new ForbiddenException("This account has no doctor profile.");
    }

    private async Task<Appointment> LoadAsync(Guid appointmentId, CancellationToken ct)
    {
        var doctorId = await CurrentDoctorIdAsync(ct);
        return await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, ct)
            ?? throw new NotFoundException("Appointment", appointmentId);
    }

    private async Task<ConsultationDto> ToDtoAsync(Guid appointmentId, CancellationToken ct)
    {
        var appointment = await db.Appointments.AsNoTracking().Where(a => a.Id == appointmentId).SelectDto().FirstAsync(ct);
        var patient = await db.Patients.AsNoTracking().FirstAsync(p => p.Id == appointment.PatientId, ct);
        var note = await db.ClinicalNotes.AsNoTracking().FirstOrDefaultAsync(n => n.AppointmentId == appointmentId, ct);
        var prescription = await ClinicalQueries.PrescriptionAsync(db, appointmentId, ct);

        var history = await db.Appointments.AsNoTracking()
            .Where(a => a.PatientId == patient.Id && a.Id != appointmentId && a.Status == AppointmentStatus.Completed)
            .OrderByDescending(a => a.StartsAt)
            .Take(10)
            .Select(a => new PastVisitDto(a.Id, a.StartsAt, a.Doctor!.FullName, a.Doctor.Specialty!.Name,
                a.ClinicalNote != null ? a.ClinicalNote.Assessment : null,
                a.ClinicalNote != null ? a.ClinicalNote.Plan : null))
            .ToListAsync(ct);

        return new ConsultationDto(
            appointment,
            new PatientChartDto(patient.Id, patient.FullName, patient.DateOfBirth, patient.PhoneNumber, patient.MedicalHistory),
            note is null ? null : new SoapNoteDto(note.Subjective, note.Objective, note.Assessment, note.Plan),
            prescription,
            history);
    }
}

internal static class ClinicalQueries
{
    public static async Task<PrescriptionDto?> PrescriptionAsync(IApplicationDbContext db, Guid appointmentId, CancellationToken ct)
    {
        var prescription = await db.Prescriptions.AsNoTracking().Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.AppointmentId == appointmentId, ct);
        return prescription is null
            ? null
            : new PrescriptionDto(prescription.Id, prescription.IssuedAt,
                prescription.Items.OrderBy(i => i.Line).Select(i => new PrescriptionItemDto(i.Drug, i.Dosage, i.Frequency, i.Duration, i.Instructions)).ToList());
    }
}
