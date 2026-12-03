using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Shared.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Scheduling;

/// <summary>Open slots for an active doctor. Used by the availability endpoint and by every booking path.</summary>
public sealed class AvailabilityService(IApplicationDbContext db, ClinicTime clinic, TimeProvider clock)
{
    public async Task<AvailabilityDto> GetAsync(Guid doctorId, DateOnly? from, int days, CancellationToken ct)
    {
        days = Math.Clamp(days, 1, SchedulingLimits.MaxAvailabilityDays);
        var now = clock.GetUtcNow();
        var today = clinic.Today(now);
        var start = from is { } f && f > today ? f : today;

        var doctor = await db.Doctors.AsNoTracking().Include(d => d.Schedule)
            .FirstOrDefaultAsync(d => d.Id == doctorId && d.IsActive, ct)
            ?? throw new NotFoundException("Doctor", doctorId);

        var rangeStart = clinic.StartOfDay(start);
        var rangeEnd = clinic.StartOfDay(start.AddDays(days));
        var leave = await db.LeaveBlocks.AsNoTracking()
            .Where(l => l.DoctorId == doctor.Id && l.StartsAt < rangeEnd && rangeStart < l.EndsAt)
            .Select(l => new { l.StartsAt, l.EndsAt })
            .ToListAsync(ct);
        var booked = await db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctor.Id && a.Status != AppointmentStatus.Cancelled && a.StartsAt < rangeEnd && rangeStart < a.EndsAt)
            .Select(a => new { a.StartsAt, a.EndsAt })
            .ToListAsync(ct);

        var blocked = leave.Select(l => new TimeSlot(l.StartsAt, l.EndsAt))
            .Concat(booked.Select(a => new TimeSlot(a.StartsAt, a.EndsAt)));
        var weekly = doctor.Schedule.Select(r => new WeeklyHoursDto(r.Day, r.Start, r.End, r.SlotMinutes));
        return new AvailabilityDto(doctor.Id, SlotCalculator.OpenSlots(weekly, blocked, start, days, clinic, now));
    }

    /// <summary>The open slot starting exactly at <paramref name="startsAt"/>, or null if it isn't offered now.</summary>
    public async Task<SlotDto?> FindOpenSlotAsync(Guid doctorId, DateTimeOffset startsAt, CancellationToken ct)
    {
        var date = DateOnly.FromDateTime(clinic.ToLocal(startsAt).DateTime);
        var availability = await GetAsync(doctorId, date, 1, ct);
        return availability.Days.SelectMany(d => d.Slots).FirstOrDefault(s => s.StartsAt == startsAt.ToUniversalTime());
    }
}
