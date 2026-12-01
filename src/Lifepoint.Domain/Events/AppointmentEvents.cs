using Lifepoint.Domain.Common;
using Lifepoint.Domain.Enums;

namespace Lifepoint.Domain.Events;

public sealed record AppointmentBooked(Guid AppointmentId, Guid DoctorId, Guid PatientId, DateTimeOffset StartsAt)
    : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record PatientCheckedIn(Guid AppointmentId, Guid DoctorId, Guid PatientId) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record AppointmentStatusChanged(Guid AppointmentId, AppointmentStatus From, AppointmentStatus To)
    : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}
