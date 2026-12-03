using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Scheduling;

public sealed record GetDoctorScheduleQuery(Guid DoctorId) : IRequest<DoctorScheduleDto>;

/// <summary>The signed-in doctor's own schedule.</summary>
public sealed record GetMyScheduleQuery : IRequest<DoctorScheduleDto>;

public sealed record SaveWeeklyHoursCommand(Guid DoctorId, SaveWeeklyHoursRequest Request) : IRequest<DoctorScheduleDto>;

public sealed record AddLeaveCommand(Guid DoctorId, AddLeaveRequest Request) : IRequest<AddLeaveResult>;

public sealed record RemoveLeaveCommand(Guid DoctorId, Guid LeaveId) : IRequest<DoctorScheduleDto>;

/// <summary>Open slots for an active doctor, starting at <paramref name="From"/> (default: clinic today).</summary>
public sealed record GetAvailabilityQuery(Guid DoctorId, DateOnly? From, int Days) : IRequest<AvailabilityDto>;

internal sealed class ScheduleHandlers(IApplicationDbContext db, ICurrentUser currentUser, ClinicTime clinic, TimeProvider clock) :
    IRequestHandler<GetDoctorScheduleQuery, DoctorScheduleDto>,
    IRequestHandler<GetMyScheduleQuery, DoctorScheduleDto>,
    IRequestHandler<SaveWeeklyHoursCommand, DoctorScheduleDto>,
    IRequestHandler<AddLeaveCommand, AddLeaveResult>,
    IRequestHandler<RemoveLeaveCommand, DoctorScheduleDto>,
    IRequestHandler<GetAvailabilityQuery, AvailabilityDto>
{
    public async Task<DoctorScheduleDto> Handle(GetDoctorScheduleQuery query, CancellationToken ct) =>
        ToDto(await LoadAsync(query.DoctorId, ct));

    public async Task<DoctorScheduleDto> Handle(GetMyScheduleQuery query, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new NotFoundException("Doctor", Guid.Empty);
        var doctorId = await db.Doctors.Where(d => d.UserId == userId).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Doctor", userId);
        return ToDto(await LoadAsync(doctorId, ct));
    }

    public async Task<DoctorScheduleDto> Handle(SaveWeeklyHoursCommand command, CancellationToken ct)
    {
        var doctor = await LoadAsync(command.DoctorId, ct);
        doctor.ReplaceWeeklySchedule(command.Request.Hours.Select(h => (h.Day, h.Start!.Value, h.End!.Value, h.SlotMinutes)));
        await db.SaveChangesAsync(ct);
        return ToDto(doctor);
    }

    public async Task<AddLeaveResult> Handle(AddLeaveCommand command, CancellationToken ct)
    {
        var doctor = await LoadAsync(command.DoctorId, ct);
        var starts = clinic.StartOfDay(command.Request.From!.Value);
        var ends = clinic.StartOfDay(command.Request.To!.Value.AddDays(1));
        if (ends <= clock.GetUtcNow())
            throw new Domain.Common.DomainException("Leave must end in the future.");

        var leave = doctor.AddLeave(starts, ends, string.IsNullOrWhiteSpace(command.Request.Reason) ? null : command.Request.Reason);
        await db.SaveChangesAsync(ct);

        var affected = await ActiveAppointments(doctor.Id).CountAsync(a => a.StartsAt < ends && starts < a.EndsAt, ct);
        return new AddLeaveResult(ToDto(leave), affected);
    }

    public async Task<DoctorScheduleDto> Handle(RemoveLeaveCommand command, CancellationToken ct)
    {
        var doctor = await LoadAsync(command.DoctorId, ct);
        if (doctor.Leave.All(l => l.Id != command.LeaveId))
            throw new NotFoundException("Leave", command.LeaveId);
        doctor.RemoveLeave(command.LeaveId);
        await db.SaveChangesAsync(ct);
        return ToDto(doctor);
    }

    public async Task<AvailabilityDto> Handle(GetAvailabilityQuery query, CancellationToken ct)
    {
        var days = Math.Clamp(query.Days, 1, SchedulingLimits.MaxAvailabilityDays);
        var now = clock.GetUtcNow();
        var today = clinic.Today(now);
        var from = query.From is { } f && f > today ? f : today;

        var doctor = await db.Doctors.AsNoTracking().Include(d => d.Schedule)
            .FirstOrDefaultAsync(d => d.Id == query.DoctorId && d.IsActive, ct)
            ?? throw new NotFoundException("Doctor", query.DoctorId);

        var rangeStart = clinic.StartOfDay(from);
        var rangeEnd = clinic.StartOfDay(from.AddDays(days));
        var leave = await db.LeaveBlocks.AsNoTracking()
            .Where(l => l.DoctorId == doctor.Id && l.StartsAt < rangeEnd && rangeStart < l.EndsAt)
            .Select(l => new { l.StartsAt, l.EndsAt })
            .ToListAsync(ct);
        var booked = await ActiveAppointments(doctor.Id)
            .Where(a => a.StartsAt < rangeEnd && rangeStart < a.EndsAt)
            .Select(a => new { a.StartsAt, a.EndsAt })
            .ToListAsync(ct);

        var blocked = leave.Select(l => new TimeSlot(l.StartsAt, l.EndsAt))
            .Concat(booked.Select(a => new TimeSlot(a.StartsAt, a.EndsAt)));
        var weekly = doctor.Schedule.Select(r => new WeeklyHoursDto(r.Day, r.Start, r.End, r.SlotMinutes));
        return new AvailabilityDto(doctor.Id, SlotCalculator.OpenSlots(weekly, blocked, from, days, clinic, now));
    }

    private IQueryable<Appointment> ActiveAppointments(Guid doctorId) =>
        db.Appointments.AsNoTracking().Where(a => a.DoctorId == doctorId && a.Status != AppointmentStatus.Cancelled);

    private async Task<DoctorProfile> LoadAsync(Guid doctorId, CancellationToken ct) =>
        await db.Doctors
            .Include(d => d.Specialty)
            .Include(d => d.Schedule)
            .Include(d => d.Leave)
            .FirstOrDefaultAsync(d => d.Id == doctorId, ct)
        ?? throw new NotFoundException("Doctor", doctorId);

    private DoctorScheduleDto ToDto(DoctorProfile d)
    {
        var now = clock.GetUtcNow();
        return new DoctorScheduleDto(
            d.Id,
            d.FullName,
            d.Specialty?.Name ?? "",
            d.Schedule.OrderBy(r => (((int)r.Day + 6) % 7)).ThenBy(r => r.Start) // Monday first
                .Select(r => new WeeklyHoursDto(r.Day, r.Start, r.End, r.SlotMinutes)).ToList(),
            d.Leave.Where(l => l.EndsAt > now).OrderBy(l => l.StartsAt).Select(ToDto).ToList());
    }

    private static LeaveDto ToDto(LeaveBlock l) => new(l.Id, l.StartsAt, l.EndsAt, l.Reason);
}
