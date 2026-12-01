using Lifepoint.Domain.ValueObjects;
using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

/// <summary>A period during which a doctor cannot be booked.</summary>
public sealed class LeaveBlock : Entity
{
    private LeaveBlock() { }

    internal LeaveBlock(Guid doctorId, DateTimeOffset startsAt, DateTimeOffset endsAt, string? reason)
    {
        var slot = new TimeSlot(startsAt, endsAt);
        DoctorId = doctorId;
        StartsAt = slot.Start;
        EndsAt = slot.End;
        Reason = reason?.Trim();
    }

    public Guid DoctorId { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public string? Reason { get; private set; }
}
