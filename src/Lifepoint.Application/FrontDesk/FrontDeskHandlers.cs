using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Booking;
using Lifepoint.Application.Common;
using Lifepoint.Application.Scheduling;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.FrontDesk;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.FrontDesk;

/// <summary>The shared calendar for one clinic day (default: today).</summary>
public sealed record GetDayCalendarQuery(DateOnly? Date) : IRequest<DayCalendarDto>;

/// <summary>Patients by name, phone, username or email, ignoring case.</summary>
public sealed record SearchPatientsQuery(string? Search, int Page, int PageSize) : IRequest<PagedResult<PatientSummaryDto>>;

public sealed record GetPatientRecordQuery(Guid PatientId) : IRequest<PatientRecordDto>;

public sealed record RegisterWalkInCommand(SavePatientRequest Request) : IRequest<PatientSummaryDto>;

public sealed record UpdatePatientCommand(Guid PatientId, SavePatientRequest Request) : IRequest<PatientRecordDto>;

public sealed record DeskBookCommand(DeskBookingRequest Request) : IRequest<AppointmentDto>;

public sealed record UrgentWalkInCommand(UrgentWalkInRequest Request) : IRequest<AppointmentDto>;

public enum DeskAction
{
    CheckIn,
    Cancel,
    NoShow,
}

public sealed record DeskAppointmentActionCommand(Guid AppointmentId, DeskAction Action) : IRequest<AppointmentDto>;

internal sealed class FrontDeskHandlers(
    IApplicationDbContext db,
    IIdentityService identity,
    AppointmentBooker booker,
    AvailabilityService availability,
    ClinicTime clinic,
    TimeProvider clock,
    PhiReadAudit phiAudit) :
    IRequestHandler<GetDayCalendarQuery, DayCalendarDto>,
    IRequestHandler<SearchPatientsQuery, PagedResult<PatientSummaryDto>>,
    IRequestHandler<GetPatientRecordQuery, PatientRecordDto>,
    IRequestHandler<RegisterWalkInCommand, PatientSummaryDto>,
    IRequestHandler<UpdatePatientCommand, PatientRecordDto>,
    IRequestHandler<DeskBookCommand, AppointmentDto>,
    IRequestHandler<UrgentWalkInCommand, AppointmentDto>,
    IRequestHandler<DeskAppointmentActionCommand, AppointmentDto>
{
    public async Task<DayCalendarDto> Handle(GetDayCalendarQuery query, CancellationToken ct)
    {
        var date = query.Date ?? clinic.Today(clock.GetUtcNow());
        var dayStart = clinic.StartOfDay(date);
        var dayEnd = clinic.StartOfDay(date.AddDays(1));

        var doctors = await db.Doctors.AsNoTracking().Where(d => d.IsActive)
            .OrderBy(d => d.FullName)
            .Select(d => new { d.Id, d.FullName, Specialty = d.Specialty!.Name })
            .ToListAsync(ct);
        var appointments = await db.Appointments.AsNoTracking()
            .Where(a => a.StartsAt < dayEnd && dayStart < a.EndsAt && a.Doctor!.IsActive)
            .OrderBy(a => a.StartsAt)
            .SelectDto()
            .ToListAsync(ct);
        var onLeave = (await db.LeaveBlocks.AsNoTracking()
            .Where(l => l.StartsAt < dayEnd && dayStart < l.EndsAt)
            .Select(l => l.DoctorId)
            .ToListAsync(ct)).ToHashSet();

        var isPast = date < clinic.Today(clock.GetUtcNow());
        var result = new List<DoctorDayDto>(doctors.Count);
        foreach (var d in doctors)
        {
            // AvailabilityService starts at today at the earliest, so past days have no open slots by definition.
            IReadOnlyList<SlotDto> open = isPast ? [] : (await availability.GetAsync(d.Id, date, 1, ct)).Days.Single().Slots;
            result.Add(new DoctorDayDto(d.Id, d.FullName, d.Specialty, onLeave.Contains(d.Id),
                appointments.Where(a => a.DoctorId == d.Id).ToList(), open));
        }

        return new DayCalendarDto(date, result);
    }

    public async Task<PagedResult<PatientSummaryDto>> Handle(SearchPatientsQuery query, CancellationToken ct)
    {
        var pageSize = Math.Clamp(query.PageSize, 1, AdminPaging.MaxPageSize);
        var page = Math.Max(query.Page, 1);

        var patients = db.Patients.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            var accountIds = await identity.FindUserIdsAsync(term, ct);
            patients = patients.Where(p =>
                p.FullName.ToLower().Contains(term) ||
                (p.PhoneNumber != null && p.PhoneNumber.Contains(term)) ||
                (p.UserId != null && accountIds.Contains(p.UserId.Value)));
        }

        var total = await patients.CountAsync(ct);
        var rows = await patients.OrderBy(p => p.FullName).ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new { p.Id, p.FullName, p.DateOfBirth, p.PhoneNumber, p.UserId })
            .ToListAsync(ct);

        var accounts = await identity.GetAccountsAsync(rows.Where(r => r.UserId != null).Select(r => r.UserId!.Value).ToArray(), ct);
        var items = rows.Select(r => new PatientSummaryDto(r.Id, r.FullName, r.DateOfBirth, r.PhoneNumber, r.UserId != null,
            r.UserId is { } u ? accounts.GetValueOrDefault(u)?.Username : null)).ToList();
        return new PagedResult<PatientSummaryDto>(items, total, page, pageSize);
    }

    public async Task<PatientRecordDto> Handle(GetPatientRecordQuery query, CancellationToken ct)
    {
        var record = await ToRecordAsync(await FindPatientAsync(query.PatientId, ct), ct);
        await phiAudit.RecordAsync(PhiReadAudit.Patient, query.PatientId, PhiReadAudit.DeskRecordFields, ct);
        return record;
    }

    public async Task<PatientSummaryDto> Handle(RegisterWalkInCommand command, CancellationToken ct)
    {
        var r = command.Request;
        var patient = PatientProfile.WalkIn(r.FullName, r.DateOfBirth!.Value, r.PhoneNumber);
        patient.MedicalHistory = string.IsNullOrWhiteSpace(r.MedicalHistory) ? null : r.MedicalHistory.Trim();
        db.Patients.Add(patient);
        await db.SaveChangesAsync(ct);
        return new PatientSummaryDto(patient.Id, patient.FullName, patient.DateOfBirth, patient.PhoneNumber, false, null);
    }

    public async Task<PatientRecordDto> Handle(UpdatePatientCommand command, CancellationToken ct)
    {
        var patient = await FindPatientAsync(command.PatientId, ct);
        var r = command.Request;
        patient.UpdateDetails(r.FullName, r.DateOfBirth!.Value);
        patient.PhoneNumber = string.IsNullOrWhiteSpace(r.PhoneNumber) ? null : r.PhoneNumber.Trim();
        patient.MedicalHistory = string.IsNullOrWhiteSpace(r.MedicalHistory) ? null : r.MedicalHistory.Trim();
        await db.SaveChangesAsync(ct);
        return await ToRecordAsync(patient, ct);
    }

    public async Task<AppointmentDto> Handle(DeskBookCommand command, CancellationToken ct)
    {
        var r = command.Request;
        var appointment = await booker.BookAsync(r.DoctorId!.Value, r.PatientId!.Value, r.StartsAt!.Value, r.Type, r.Reason, ct);
        return await DtoAsync(appointment.Id, ct);
    }

    public async Task<AppointmentDto> Handle(UrgentWalkInCommand command, CancellationToken ct)
    {
        var r = command.Request;
        var today = clinic.Today(clock.GetUtcNow());

        var candidates = r.DoctorId is { } doctorId
            ? [doctorId]
            : await db.Doctors.AsNoTracking()
                .Where(d => d.IsActive && (r.SpecialtyId == null || d.SpecialtyId == r.SpecialtyId))
                .Select(d => d.Id)
                .ToListAsync(ct);

        (Guid DoctorId, SlotDto Slot)? earliest = null;
        foreach (var id in candidates)
        {
            var first = (await availability.GetAsync(id, today, 1, ct)).Days.Single().Slots.FirstOrDefault();
            if (first is not null && (earliest is null || first.StartsAt < earliest.Value.Slot.StartsAt))
                earliest = (id, first);
        }

        if (earliest is not { } pick)
            throw new Domain.Common.DomainException("No doctor has a free slot left today. Book the patient for another day.");

        var appointment = await booker.BookAsync(pick.DoctorId, r.PatientId!.Value, pick.Slot.StartsAt, VisitType.InClinic,
            string.IsNullOrWhiteSpace(r.Reason) ? "Urgent walk-in" : r.Reason, ct);
        appointment.CheckIn(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DtoAsync(appointment.Id, ct);
    }

    public async Task<AppointmentDto> Handle(DeskAppointmentActionCommand command, CancellationToken ct)
    {
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == command.AppointmentId, ct)
            ?? throw new NotFoundException("Appointment", command.AppointmentId);
        var now = clock.GetUtcNow();

        switch (command.Action)
        {
            case DeskAction.CheckIn:
                if (clinic.Today(appointment.StartsAt) != clinic.Today(now))
                    throw new Domain.Common.DomainException("Patients can only be checked in on the day of their visit.");
                appointment.CheckIn(now);
                break;
            case DeskAction.Cancel:
                appointment.Cancel();
                break;
            case DeskAction.NoShow:
                appointment.MarkNoShow(now);
                break;
        }

        await db.SaveChangesAsync(ct);
        return await DtoAsync(appointment.Id, ct);
    }

    private async Task<PatientProfile> FindPatientAsync(Guid id, CancellationToken ct) =>
        await db.Patients.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Patient", id);

    private Task<AppointmentDto> DtoAsync(Guid appointmentId, CancellationToken ct) =>
        db.Appointments.AsNoTracking().Where(a => a.Id == appointmentId).SelectDto().FirstAsync(ct);

    private async Task<PatientRecordDto> ToRecordAsync(PatientProfile p, CancellationToken ct)
    {
        var account = p.UserId is { } userId ? (await identity.GetAccountsAsync([userId], ct)).GetValueOrDefault(userId) : null;
        var visits = await db.Appointments.AsNoTracking()
            .Where(a => a.PatientId == p.Id)
            .OrderByDescending(a => a.StartsAt)
            .Take(100)
            .SelectDto()
            .ToListAsync(ct);
        return new PatientRecordDto(
            new PatientSummaryDto(p.Id, p.FullName, p.DateOfBirth, p.PhoneNumber, p.UserId != null, account?.Username),
            account?.Email,
            p.MedicalHistory,
            visits);
    }
}
