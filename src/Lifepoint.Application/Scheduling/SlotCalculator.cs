using Lifepoint.Domain.ValueObjects;
using Lifepoint.Shared.Scheduling;

namespace Lifepoint.Application.Scheduling;

/// <summary>
/// Turns weekly hours into bookable slots, then removes slots that are in the past, inside leave, or overlapping a
/// visit already on the calendar. Pure, so it can be tested without a database.
/// </summary>
public static class SlotCalculator
{
    public static IReadOnlyList<DayAvailabilityDto> OpenSlots(
        IEnumerable<WeeklyHoursDto> weeklyHours,
        IEnumerable<TimeSlot> blocked,
        DateOnly fromDate,
        int days,
        ClinicTime clinic,
        DateTimeOffset now)
    {
        var hoursByDay = weeklyHours.GroupBy(h => h.Day).ToDictionary(g => g.Key, g => g.OrderBy(h => h.Start).ToList());
        var busy = blocked.OrderBy(b => b.Start).ToList();
        var result = new List<DayAvailabilityDto>(days);

        for (var i = 0; i < days; i++)
        {
            var date = fromDate.AddDays(i);
            var slots = new List<SlotDto>();
            foreach (var hours in hoursByDay.GetValueOrDefault(date.DayOfWeek) ?? [])
            {
                var dayStart = clinic.ToInstant(date, hours.Start);
                var dayEnd = clinic.ToInstant(date, hours.End);
                for (var start = dayStart; start.AddMinutes(hours.SlotMinutes) <= dayEnd; start = start.AddMinutes(hours.SlotMinutes))
                {
                    var slot = new TimeSlot(start, start.AddMinutes(hours.SlotMinutes));
                    if (slot.Start > now && !busy.Any(b => b.Overlaps(slot)))
                        slots.Add(new SlotDto(slot.Start, slot.End));
                }
            }
            result.Add(new DayAvailabilityDto(date, slots));
        }

        return result;
    }
}
