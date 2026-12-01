using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

/// <summary>Recurring working hours for one weekday, split into fixed-length bookable slots.</summary>
public sealed class WeeklyScheduleRule : Entity
{
    private WeeklyScheduleRule() { }

    internal WeeklyScheduleRule(Guid doctorId, DayOfWeek day, TimeOnly start, TimeOnly end, int slotMinutes)
    {
        if (end <= start)
            throw new DomainException("Working hours must end after they start.");
        if (slotMinutes is < 5 or > 240)
            throw new DomainException("Slot duration must be between 5 and 240 minutes.");
        if ((end - start).TotalMinutes < slotMinutes)
            throw new DomainException("Working hours are shorter than a single slot.");

        DoctorId = doctorId;
        Day = day;
        Start = start;
        End = end;
        SlotMinutes = slotMinutes;
    }

    public Guid DoctorId { get; private set; }
    public DayOfWeek Day { get; private set; }
    public TimeOnly Start { get; private set; }
    public TimeOnly End { get; private set; }
    public int SlotMinutes { get; private set; }
}
