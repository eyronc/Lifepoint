namespace Lifepoint.Shared.Scheduling;

/// <summary>Working hours for one weekday, in clinic local time.</summary>
public sealed record WeeklyHoursDto(DayOfWeek Day, TimeOnly Start, TimeOnly End, int SlotMinutes);

public sealed record LeaveDto(Guid Id, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Reason);

public sealed record DoctorScheduleDto(
    Guid DoctorId,
    string DoctorName,
    string SpecialtyName,
    IReadOnlyList<WeeklyHoursDto> WeeklyHours,
    IReadOnlyList<LeaveDto> UpcomingLeave);

public sealed record SlotDto(DateTimeOffset StartsAt, DateTimeOffset EndsAt);

/// <summary>Open slots per clinic-local day for one doctor.</summary>
public sealed record AvailabilityDto(Guid DoctorId, IReadOnlyList<DayAvailabilityDto> Days);

public sealed record DayAvailabilityDto(DateOnly Date, IReadOnlyList<SlotDto> Slots);

/// <summary>One row of the weekly-hours editor. Mutable so it can bind to a Blazor form.</summary>
public sealed class WeeklyHoursItem
{
    public DayOfWeek Day { get; set; } = DayOfWeek.Monday;
    public TimeOnly? Start { get; set; } = new(9, 0);
    public TimeOnly? End { get; set; } = new(17, 0);
    public int SlotMinutes { get; set; } = 30;
}

/// <summary>Replaces the doctor's whole weekly schedule. An empty list means the doctor takes no bookings.</summary>
public sealed class SaveWeeklyHoursRequest
{
    public List<WeeklyHoursItem> Hours { get; set; } = [];
}

/// <summary>Whole days off, from <see cref="From"/> to <see cref="To"/> inclusive, in clinic local time.</summary>
public sealed class AddLeaveRequest
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Reason { get; set; }
}

/// <param name="AffectedAppointments">Booked visits that fall inside the new leave and need rescheduling.</param>
public sealed record AddLeaveResult(LeaveDto Leave, int AffectedAppointments);

public static class SchedulingLimits
{
    public const int MaxAvailabilityDays = 31;
    public const int MaxLeaveDays = 366;
}
