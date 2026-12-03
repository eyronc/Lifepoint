using Lifepoint.Domain.Common;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.Events;
using Lifepoint.Domain.ValueObjects;

namespace Lifepoint.Domain.Entities;

public sealed class Appointment : Entity, IAuditable
{
    private static readonly Dictionary<AppointmentStatus, AppointmentStatus[]> AllowedTransitions = new()
    {
        [AppointmentStatus.Scheduled] = [AppointmentStatus.CheckedIn, AppointmentStatus.Cancelled, AppointmentStatus.NoShow],
        [AppointmentStatus.CheckedIn] = [AppointmentStatus.InProgress, AppointmentStatus.Cancelled],
        [AppointmentStatus.InProgress] = [AppointmentStatus.Completed],
        [AppointmentStatus.Completed] = [],
        [AppointmentStatus.Cancelled] = [],
        [AppointmentStatus.NoShow] = [],
    };

    private Appointment() { }

    private Appointment(Guid doctorId, Guid patientId, TimeSlot slot, AppointmentType type, string? reason)
    {
        DoctorId = doctorId;
        PatientId = patientId;
        StartsAt = slot.Start;
        EndsAt = slot.End;
        Type = type;
        Reason = reason?.Trim();
        Status = AppointmentStatus.Scheduled;
    }

    public Guid DoctorId { get; private set; }
    public DoctorProfile? Doctor { get; private set; }
    public Guid PatientId { get; private set; }
    public PatientProfile? Patient { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public AppointmentType Type { get; private set; }
    public AppointmentStatus Status { get; private set; }
    public string? Reason { get; private set; }
    public ClinicalNote? ClinicalNote { get; private set; }
    public Prescription? Prescription { get; private set; }

    /// <summary>When the patient said they are ready (online waiting room). Null until then.</summary>
    public DateTimeOffset? PatientReadyAt { get; private set; }

    /// <summary>Optimistic concurrency token (mapped to PostgreSQL xmin).</summary>
    public uint Version { get; private set; }

    public TimeSlot Slot => new(StartsAt, EndsAt);

    public static Appointment Book(
        Guid doctorId, Guid patientId, TimeSlot slot, AppointmentType type, string? reason, DateTimeOffset now)
    {
        if (slot.Start <= now)
            throw new DomainException("Appointments must be booked in the future.");

        var appointment = new Appointment(doctorId, patientId, slot, type, reason);
        appointment.Raise(new AppointmentBooked(appointment.Id, doctorId, patientId, slot.Start));
        return appointment;
    }

    /// <summary>The patient has arrived at the front desk, so they are ready to be seen.</summary>
    public void CheckIn(DateTimeOffset now)
    {
        TransitionTo(AppointmentStatus.CheckedIn);
        PatientReadyAt ??= now;
        Raise(new PatientCheckedIn(Id, DoctorId, PatientId));
    }

    /// <summary>How early before a video visit the patient may enter the online waiting room.</summary>
    public static readonly TimeSpan WaitingRoomOpensBefore = TimeSpan.FromMinutes(15);

    /// <summary>
    /// The online check-in of a video visit: the patient says they are ready, from <see cref="WaitingRoomOpensBefore"/>
    /// the start until the slot ends. Repeating it once checked in (a reopened tab, a dropped call) changes nothing.
    /// </summary>
    public void JoinWaitingRoom(DateTimeOffset now)
    {
        if (Type != AppointmentType.Telemedicine)
            throw new DomainException("Only video visits have an online waiting room. Check in at the front desk.");
        if (Status is AppointmentStatus.CheckedIn or AppointmentStatus.InProgress)
            return;
        if (Status != AppointmentStatus.Scheduled)
            throw new DomainException("This visit is no longer open.");
        if (now < StartsAt - WaitingRoomOpensBefore)
            throw new DomainException($"The waiting room opens {WaitingRoomOpensBefore.TotalMinutes:0} minutes before your visit.");
        if (now >= EndsAt)
            throw new DomainException("This visit's time has passed. Book a new one.");
        CheckIn(now);
    }

    public void Start() => TransitionTo(AppointmentStatus.InProgress);

    public void Complete() => TransitionTo(AppointmentStatus.Completed);

    public void Cancel() => TransitionTo(AppointmentStatus.Cancelled);

    public void MarkNoShow(DateTimeOffset now)
    {
        if (now < EndsAt)
            throw new DomainException("An appointment can only be marked as a no-show after its slot has ended.");
        TransitionTo(AppointmentStatus.NoShow);
    }

    private void TransitionTo(AppointmentStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
            throw new DomainException($"Cannot move an appointment from {Status} to {next}.");

        var previous = Status;
        Status = next;
        Raise(new AppointmentStatusChanged(Id, previous, next));
    }
}
