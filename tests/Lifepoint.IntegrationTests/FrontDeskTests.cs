using FluentAssertions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Booking;
using Lifepoint.Application.FrontDesk;
using Lifepoint.Application.Scheduling;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.FrontDesk;
using Lifepoint.Shared.Scheduling;
using MediatR;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class FrontDeskTests(PostgresFixture fx)
{
    private static readonly ClinicTime Clinic = new();

    private Task<T> Send<T>(IRequest<T> request) => TestServices.SendAsync(fx.Services, request);

    private static DateOnly Today => Clinic.Today(DateTimeOffset.UtcNow);

    /// <summary>
    /// A doctor bookable all day in 5-minute slots, so "today" always has a free slot later on (except in the last
    /// five minutes before clinic midnight).
    /// </summary>
    private async Task<DoctorDto> NewDoctorAsync(Guid? specialtyId = null)
    {
        specialtyId ??= (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = $"Spec-{Guid.NewGuid():N}"[..17] }))).Value!.Id;
        var tag = Guid.NewGuid().ToString("N")[..10];
        var doctor = (await Send(new CreateDoctorCommand(new CreateDoctorRequest
        {
            FullName = $"Dr. {tag}", Username = $"doc.{tag}", Email = $"doc.{tag}@example.com",
            SpecialtyId = specialtyId, LicenseNumber = $"PRC-{tag}", Password = "Str0ngPassword", ConfirmPassword = "Str0ngPassword",
        }))).Value!;
        await Send(new SaveWeeklyHoursCommand(doctor.Id, new SaveWeeklyHoursRequest
        {
            Hours = Enum.GetValues<DayOfWeek>().Select(d => new WeeklyHoursItem { Day = d, Start = new(0, 0), End = new(23, 55), SlotMinutes = 5 }).ToList(),
        }));
        return doctor;
    }

    private Task<PatientSummaryDto> WalkInAsync(string? name = null, string? phone = null) =>
        Send(new RegisterWalkInCommand(new SavePatientRequest
        {
            FullName = name ?? $"Walk-in {Guid.NewGuid():N}"[..20],
            DateOfBirth = new DateOnly(1975, 7, 9),
            PhoneNumber = phone,
            MedicalHistory = "Hypertension",
        }));

    private async Task<SlotDto> FirstOpenSlotAsync(Guid doctorId, DateOnly date) =>
        (await Send(new GetAvailabilityQuery(doctorId, date, 1))).Days.Single().Slots.First();

    [Fact]
    public async Task Walk_ins_get_a_record_without_an_online_account()
    {
        var walkIn = await WalkInAsync("Lola Remedios");

        walkIn.HasOnlineAccount.Should().BeFalse();
        var record = await Send(new GetPatientRecordQuery(walkIn.Id));
        record.Patient.FullName.Should().Be("Lola Remedios");
        record.MedicalHistory.Should().Be("Hypertension");
        record.Email.Should().BeNull();
    }

    [Fact]
    public async Task Patient_search_matches_name_phone_and_online_username()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var byName = await WalkInAsync($"Ramon {tag}");
        var phone = $"0917{Random.Shared.Next(1000000, 9999999)}";
        var byPhone = await WalkInAsync(phone: phone);
        var username = $"online.{tag}";
        await TestServices.WithIdentityAsync(fx.Services, i => i.RegisterPatientAsync(new RegisterPatientRequest
        {
            FullName = "Online Patient", Username = username, Email = $"{username}@example.com",
            DateOfBirth = new DateOnly(1990, 1, 1), Password = "Str0ngPassword", ConfirmPassword = "Str0ngPassword",
        }, default));

        (await Send(new SearchPatientsQuery(tag.ToUpperInvariant(), 1, 10))).Items.Select(p => p.FullName)
            .Should().BeEquivalentTo($"Ramon {tag}", "Online Patient");
        (await Send(new SearchPatientsQuery(phone, 1, 10))).Items.Should().ContainSingle(p => p.Id == byPhone.Id);
        (await Send(new SearchPatientsQuery(username, 1, 10))).Items.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { HasOnlineAccount = true, Username = username });
        byName.Should().NotBeNull();
    }

    [Fact]
    public async Task Desk_bookings_and_online_bookings_share_one_calendar()
    {
        var doctor = await NewDoctorAsync();
        var walkIn = await WalkInAsync();
        var tomorrow = Today.AddDays(1);
        var slot = await FirstOpenSlotAsync(doctor.Id, tomorrow);

        var booked = await Send(new DeskBookCommand(new DeskBookingRequest
        {
            PatientId = walkIn.Id, DoctorId = doctor.Id, StartsAt = slot.StartsAt, Type = VisitType.Telemedicine, Reason = "Phone booking",
        }));

        var day = (await Send(new GetDayCalendarQuery(tomorrow))).Doctors.Single(d => d.DoctorId == doctor.Id);
        day.Appointments.Should().ContainSingle(a => a.Id == booked.Id && a.PatientName == walkIn.FullName && a.Type == VisitType.Telemedicine);
        day.OpenSlots.Should().NotContain(s => s.StartsAt == slot.StartsAt);
        day.OnLeave.Should().BeFalse();
    }

    [Fact]
    public async Task Calendar_marks_leave_and_offers_nothing_on_past_days()
    {
        var doctor = await NewDoctorAsync();
        var away = Today.AddDays(3);
        await Send(new AddLeaveCommand(doctor.Id, new AddLeaveRequest { From = away, To = away }));

        var leaveDay = (await Send(new GetDayCalendarQuery(away))).Doctors.Single(d => d.DoctorId == doctor.Id);
        leaveDay.OnLeave.Should().BeTrue();
        leaveDay.OpenSlots.Should().BeEmpty();

        (await Send(new GetDayCalendarQuery(Today.AddDays(-1)))).Doctors.Single(d => d.DoctorId == doctor.Id)
            .OpenSlots.Should().BeEmpty();
    }

    [Fact]
    public async Task Urgent_walk_in_takes_the_earliest_slot_today_and_is_checked_in()
    {
        var specialty = (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = $"Urgent-{Guid.NewGuid():N}"[..19] }))).Value!.Id;
        var busy = await NewDoctorAsync(specialty);
        var free = await NewDoctorAsync(specialty);
        // Fill busy's first open slot so free's first slot today is strictly earlier.
        var busyFirst = await FirstOpenSlotAsync(busy.Id, Today);
        await Send(new DeskBookCommand(new DeskBookingRequest { PatientId = (await WalkInAsync()).Id, DoctorId = busy.Id, StartsAt = busyFirst.StartsAt }));
        var expected = await FirstOpenSlotAsync(free.Id, Today);
        var patient = await WalkInAsync();

        var urgent = await Send(new UrgentWalkInCommand(new UrgentWalkInRequest { PatientId = patient.Id, SpecialtyId = specialty }));

        urgent.Should().BeEquivalentTo(new
        {
            DoctorId = free.Id, StartsAt = expected.StartsAt, Status = VisitStatus.CheckedIn, PatientReady = true, Reason = "Urgent walk-in",
        });
    }

    [Fact]
    public async Task Urgent_walk_in_with_no_free_doctor_today_is_refused()
    {
        var specialty = (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = $"Empty-{Guid.NewGuid():N}"[..18] }))).Value!.Id;
        var doctor = await NewDoctorAsync(specialty);
        await Send(new AddLeaveCommand(doctor.Id, new AddLeaveRequest { From = Today, To = Today }));

        var patient = await WalkInAsync();

        await FluentActions.Awaiting(() => Send(new UrgentWalkInCommand(new UrgentWalkInRequest { PatientId = patient.Id, SpecialtyId = specialty })))
            .Should().ThrowAsync<Lifepoint.Domain.Common.DomainException>().WithMessage("No doctor has a free slot left today*");
    }

    [Fact]
    public async Task Check_in_works_on_the_visit_day_only_and_no_show_only_after_it_ends()
    {
        var doctor = await NewDoctorAsync();
        var patient = await WalkInAsync();
        var todaySlot = await FirstOpenSlotAsync(doctor.Id, Today);
        var tomorrowSlot = await FirstOpenSlotAsync(doctor.Id, Today.AddDays(1));
        var today = await Send(new DeskBookCommand(new DeskBookingRequest { PatientId = patient.Id, DoctorId = doctor.Id, StartsAt = todaySlot.StartsAt }));
        var tomorrow = await Send(new DeskBookCommand(new DeskBookingRequest { PatientId = patient.Id, DoctorId = doctor.Id, StartsAt = tomorrowSlot.StartsAt }));

        await FluentActions.Awaiting(() => Send(new DeskAppointmentActionCommand(tomorrow.Id, DeskAction.CheckIn)))
            .Should().ThrowAsync<Lifepoint.Domain.Common.DomainException>();
        await FluentActions.Awaiting(() => Send(new DeskAppointmentActionCommand(tomorrow.Id, DeskAction.NoShow)))
            .Should().ThrowAsync<Lifepoint.Domain.Common.DomainException>();

        var checkedIn = await Send(new DeskAppointmentActionCommand(today.Id, DeskAction.CheckIn));
        checkedIn.Status.Should().Be(VisitStatus.CheckedIn);
        checkedIn.PatientReady.Should().BeTrue();

        (await Send(new DeskAppointmentActionCommand(tomorrow.Id, DeskAction.Cancel))).Status.Should().Be(VisitStatus.Cancelled);
        (await Send(new GetPatientRecordQuery(patient.Id))).Visits.Select(v => v.Id).Should().Equal(tomorrow.Id, today.Id);
    }

    [Fact]
    public async Task Desk_can_update_any_patients_details()
    {
        var patient = await WalkInAsync();

        var updated = await Send(new UpdatePatientCommand(patient.Id, new SavePatientRequest
        {
            FullName = "Corrected Name", DateOfBirth = new DateOnly(1976, 7, 9), PhoneNumber = "0917 000 1111", MedicalHistory = "None",
        }));

        updated.Patient.Should().BeEquivalentTo(new { FullName = "Corrected Name", DateOfBirth = new DateOnly(1976, 7, 9), PhoneNumber = "0917 000 1111" });
        updated.MedicalHistory.Should().Be("None");
    }
}
