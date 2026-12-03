using FluentAssertions;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.Events;
using Lifepoint.Domain.ValueObjects;

namespace Lifepoint.UnitTests.Domain;

public class AppointmentTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSlot Slot = new(Now.AddHours(1), Now.AddHours(1).AddMinutes(30));

    private static Appointment Book() =>
        Appointment.Book(Guid.NewGuid(), Guid.NewGuid(), Slot, AppointmentType.Telemedicine, "Follow-up", Now);

    [Fact]
    public void Booking_starts_scheduled_and_raises_AppointmentBooked()
    {
        var appointment = Book();
        appointment.Status.Should().Be(AppointmentStatus.Scheduled);
        appointment.DomainEvents.Should().ContainSingle(e => e is AppointmentBooked);
    }

    [Fact]
    public void Cannot_book_in_the_past()
    {
        var past = new TimeSlot(Now.AddHours(-1), Now.AddMinutes(-30));
        FluentActions.Invoking(() => Appointment.Book(Guid.NewGuid(), Guid.NewGuid(), past, AppointmentType.InClinic, null, Now))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void Follows_happy_path_and_raises_check_in_for_waiting_room()
    {
        var appointment = Book();
        appointment.CheckIn(DateTimeOffset.UtcNow);
        appointment.Start();
        appointment.Complete();

        appointment.Status.Should().Be(AppointmentStatus.Completed);
        appointment.DomainEvents.Should().ContainSingle(e => e is PatientCheckedIn);
    }

    [Theory]
    [InlineData("complete")]
    [InlineData("start")]
    public void Rejects_skipping_states(string action)
    {
        var appointment = Book();
        Action act = action == "complete" ? appointment.Complete : appointment.Start;
        act.Should().Throw<DomainException>();
        appointment.Status.Should().Be(AppointmentStatus.Scheduled);
    }

    [Fact]
    public void Cancelled_is_terminal()
    {
        var appointment = Book();
        appointment.Cancel();
        appointment.Invoking(a => a.CheckIn(DateTimeOffset.UtcNow)).Should().Throw<DomainException>();
    }

    [Fact]
    public void No_show_only_after_slot_has_ended()
    {
        var appointment = Book();
        appointment.Invoking(a => a.MarkNoShow(Slot.End.AddMinutes(-1))).Should().Throw<DomainException>();

        appointment.MarkNoShow(Slot.End);
        appointment.Status.Should().Be(AppointmentStatus.NoShow);
    }

    [Fact]
    public void Waiting_room_opens_15_minutes_before_a_video_visit()
    {
        var appointment = Book();
        FluentActions.Invoking(() => appointment.JoinWaitingRoom(Slot.Start.AddMinutes(-16)))
            .Should().Throw<DomainException>().WithMessage("*15 minutes before*");

        var at = Slot.Start.AddMinutes(-15);
        appointment.JoinWaitingRoom(at);

        appointment.Status.Should().Be(AppointmentStatus.CheckedIn);
        appointment.PatientReadyAt.Should().Be(at);
        appointment.DomainEvents.Should().ContainSingle(e => e is PatientCheckedIn);
    }

    [Fact]
    public void Rejoining_the_waiting_room_changes_nothing()
    {
        var appointment = Book();
        appointment.JoinWaitingRoom(Slot.Start);
        appointment.JoinWaitingRoom(Slot.Start.AddMinutes(5));
        appointment.Start();
        appointment.JoinWaitingRoom(Slot.Start.AddMinutes(10));

        appointment.Status.Should().Be(AppointmentStatus.InProgress);
        appointment.PatientReadyAt.Should().Be(Slot.Start);
        appointment.DomainEvents.OfType<PatientCheckedIn>().Should().ContainSingle();
    }

    [Fact]
    public void Waiting_room_closes_when_the_slot_ends()
    {
        FluentActions.Invoking(() => Book().JoinWaitingRoom(Slot.End))
            .Should().Throw<DomainException>().WithMessage("*passed*");
    }

    [Fact]
    public void Clinic_and_closed_visits_have_no_waiting_room()
    {
        var clinic = Appointment.Book(Guid.NewGuid(), Guid.NewGuid(), Slot, AppointmentType.InClinic, null, Now);
        FluentActions.Invoking(() => clinic.JoinWaitingRoom(Slot.Start))
            .Should().Throw<DomainException>().WithMessage("*front desk*");

        var cancelled = Book();
        cancelled.Cancel();
        FluentActions.Invoking(() => cancelled.JoinWaitingRoom(Slot.Start))
            .Should().Throw<DomainException>().WithMessage("*no longer open*");
    }

    [Fact]
    public void Ui_and_domain_agree_on_when_the_waiting_room_opens() =>
        Lifepoint.Shared.Booking.VideoVisits.WaitingRoomOpensBefore.Should().Be(Appointment.WaitingRoomOpensBefore);
}
