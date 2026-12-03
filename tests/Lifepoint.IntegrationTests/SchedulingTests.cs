using FluentAssertions;
using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Common;
using Lifepoint.Application.Scheduling;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Infrastructure.Identity;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class SchedulingTests(PostgresFixture fx) : IAsyncLifetime
{
    private static readonly ClinicTime Clinic = new();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private ServiceProvider _services = null!;

    public async Task InitializeAsync() =>
        _services = await TestServices.BuildAsync(fx, s => s.AddSingleton(_currentUser));

    public async Task DisposeAsync() => await _services.DisposeAsync();

    private Task<T> Send<T>(IRequest<T> request) => TestServices.SendAsync(_services, request);

    /// <summary>A doctor working every day 08:00-18:00 clinic time in 60-minute slots.</summary>
    private async Task<DoctorDto> NewDoctorAsync()
    {
        var specialty = (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = $"Spec-{Guid.NewGuid():N}"[..17] }))).Value!;
        var tag = Guid.NewGuid().ToString("N")[..10];
        var doctor = (await Send(new CreateDoctorCommand(new CreateDoctorRequest
        {
            FullName = $"Dr. {tag}",
            Username = $"doc.{tag}",
            Email = $"doc.{tag}@example.com",
            SpecialtyId = specialty.Id,
            LicenseNumber = $"PRC-{tag}",
            Password = "Str0ngPassword",
            ConfirmPassword = "Str0ngPassword",
        }))).Value!;
        await Send(new SaveWeeklyHoursCommand(doctor.Id, new SaveWeeklyHoursRequest
        {
            Hours = Enum.GetValues<DayOfWeek>().Select(d => new WeeklyHoursItem { Day = d, Start = new(8, 0), End = new(18, 0), SlotMinutes = 60 }).ToList(),
        }));
        return doctor;
    }

    private static DateOnly InDays(int days) => Clinic.Today(DateTimeOffset.UtcNow).AddDays(days);

    private async Task BookAsync(Guid doctorId, DateOnly date, int hour)
    {
        await using var db = fx.CreateContext();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = $"u{Guid.NewGuid():N}", FullName = "Patient" };
        var patient = new PatientProfile(user.Id, "Patient", new DateOnly(1990, 1, 1));
        db.Users.Add(user);
        db.Patients.Add(patient);
        var start = Clinic.ToInstant(date, new TimeOnly(hour, 0));
        db.Appointments.Add(Appointment.Book(doctorId, patient.Id, new TimeSlot(start, start.AddHours(1)),
            AppointmentType.InClinic, null, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Weekly_hours_are_saved_and_replaced_as_a_whole()
    {
        var doctor = await NewDoctorAsync();

        var saved = await Send(new SaveWeeklyHoursCommand(doctor.Id, new SaveWeeklyHoursRequest
        {
            Hours = [new() { Day = DayOfWeek.Tuesday, Start = new(13, 0), End = new(17, 0), SlotMinutes = 20 }],
        }));

        saved.WeeklyHours.Should().ContainSingle().Which.Should().Be(new WeeklyHoursDto(DayOfWeek.Tuesday, new(13, 0), new(17, 0), 20));
        (await Send(new GetDoctorScheduleQuery(doctor.Id))).WeeklyHours.Should().ContainSingle("the old seven rows are gone");
    }

    [Fact]
    public async Task Availability_skips_booked_visits_and_leave()
    {
        var doctor = await NewDoctorAsync();
        var day = InDays(3);
        await BookAsync(doctor.Id, day, 10);
        await Send(new AddLeaveCommand(doctor.Id, new AddLeaveRequest { From = InDays(4), To = InDays(4) }));

        var availability = await Send(new GetAvailabilityQuery(doctor.Id, day, 2));

        availability.Days.Should().HaveCount(2);
        availability.Days[0].Slots.Should().HaveCount(9, "10 hourly slots minus the 10:00 booking");
        availability.Days[0].Slots.Should().NotContain(s => s.StartsAt == Clinic.ToInstant(day, new TimeOnly(10, 0)));
        availability.Days[1].Slots.Should().BeEmpty("the doctor is on leave");
    }

    [Fact]
    public async Task Adding_leave_reports_the_visits_it_affects_and_can_be_removed()
    {
        var doctor = await NewDoctorAsync();
        await BookAsync(doctor.Id, InDays(5), 9);
        await BookAsync(doctor.Id, InDays(6), 9);

        var added = await Send(new AddLeaveCommand(doctor.Id, new AddLeaveRequest { From = InDays(5), To = InDays(6), Reason = "Conference" }));

        added.AffectedAppointments.Should().Be(2);
        added.Leave.Reason.Should().Be("Conference");
        (await Send(new GetDoctorScheduleQuery(doctor.Id))).UpcomingLeave.Should().ContainSingle();

        (await Send(new RemoveLeaveCommand(doctor.Id, added.Leave.Id))).UpcomingLeave.Should().BeEmpty();
        await FluentActions.Awaiting(() => Send(new RemoveLeaveCommand(doctor.Id, added.Leave.Id))).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Inactive_doctors_offer_no_availability()
    {
        var doctor = await NewDoctorAsync();
        await Send(new SetDoctorActiveCommand(doctor.Id, false));

        await FluentActions.Awaiting(() => Send(new GetAvailabilityQuery(doctor.Id, null, 7))).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task A_doctor_reads_their_own_schedule()
    {
        var doctor = await NewDoctorAsync();
        var userId = await TestServices.WithIdentityAsync(_services, async i =>
            (await i.LoginAsync(doctor.Username, "Str0ngPassword", default)).Value!.UserId);
        _currentUser.UserId.Returns(userId);

        var mine = await Send(new GetMyScheduleQuery());

        mine.DoctorId.Should().Be(doctor.Id);
        mine.WeeklyHours.Should().HaveCount(7);
    }
}
