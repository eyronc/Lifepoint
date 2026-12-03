using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Application.Scheduling;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Shared.Booking;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Booking;

/// <summary>
/// The one way a visit gets on the calendar, whoever books it (patient online or front desk). The slot must be one
/// the doctor currently offers; the database's exclusion constraints catch two bookings racing for it.
/// </summary>
public sealed class AppointmentBooker(IApplicationDbContext db, AvailabilityService availability, TimeProvider clock)
{
    public async Task<Appointment> BookAsync(
        Guid doctorId, Guid patientId, DateTimeOffset startsAt, VisitType type, string? reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (startsAt > now.AddDays(BookingLimits.BookingWindowDays))
            throw new Domain.Common.DomainException($"Visits can be booked up to {BookingLimits.BookingWindowDays} days ahead.");

        var slot = await availability.FindOpenSlotAsync(doctorId, startsAt, ct)
            ?? throw new SlotTakenException(patientConflict: false);

        return await AddAsync(doctorId, patientId, new TimeSlot(slot.StartsAt, slot.EndsAt), type, reason, now, ct);
    }

    /// <summary>
    /// Books an exact time without checking the weekly hours, for urgent walk-ins the front desk fits in. Overlaps
    /// are still impossible: the database rejects them.
    /// </summary>
    public Task<Appointment> BookExactAsync(
        Guid doctorId, Guid patientId, TimeSlot slot, VisitType type, string? reason, CancellationToken ct) =>
        AddAsync(doctorId, patientId, slot, type, reason, clock.GetUtcNow(), ct);

    private async Task<Appointment> AddAsync(
        Guid doctorId, Guid patientId, TimeSlot slot, VisitType type, string? reason, DateTimeOffset now, CancellationToken ct)
    {
        if (!await db.Patients.AnyAsync(p => p.Id == patientId, ct))
            throw new NotFoundException("Patient", patientId);

        var appointment = Appointment.Book(doctorId, patientId, slot, ToDomain(type),
            string.IsNullOrWhiteSpace(reason) ? null : reason, now);
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(ct);
        return appointment;
    }

    internal static AppointmentType ToDomain(VisitType type) => Enum.Parse<AppointmentType>(type.ToString());
}
