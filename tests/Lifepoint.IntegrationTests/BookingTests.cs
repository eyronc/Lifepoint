using FluentAssertions;
using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Booking;
using Lifepoint.Application.Common;
using Lifepoint.Application.Scheduling;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class BookingTests(PostgresFixture fx)
{
    private static readonly ClinicTime Clinic = new();
    private Task<T> Send<T>(IRequest<T> request) => TestServices.SendAsync(fx.Services, request);

    private static DateOnly InDays(int days) => Clinic.Today(DateTimeOffset.UtcNow).AddDays(days);

    private static DateTimeOffset At(DateOnly date, int hour) => Clinic.ToInstant(date, new TimeOnly(hour, 0));

    private async Task<DoctorDto> NewDoctorAsync(string? specialtyName = null)
    {
        var specialty = (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = specialtyName ?? $"Spec-{Guid.NewGuid():N}"[..17] }))).Value!;
        var tag = Guid.NewGuid().ToString("N")[..10];
        var doctor = (await Send(new CreateDoctorCommand(new CreateDoctorRequest
        {
            FullName = $"Dr. {tag}", Username = $"doc.{tag}", Email = $"doc.{tag}@example.com",
            SpecialtyId = specialty.Id, LicenseNumber = $"PRC-{tag}", Password = "Str0ngPassword", ConfirmPassword = "Str0ngPassword",
        }))).Value!;
        await Send(new SaveWeeklyHoursCommand(doctor.Id, new SaveWeeklyHoursRequest
        {
            Hours = Enum.GetValues<DayOfWeek>().Select(d => new WeeklyHoursItem { Day = d, Start = new(8, 0), End = new(18, 0), SlotMinutes = 60 }).ToList(),
        }));
        return doctor;
    }

    /// <summary>Registers a patient and makes them the current user. Returns their user id.</summary>
    private async Task<Guid> SignInNewPatientAsync()
    {
        var tag = Guid.NewGuid().ToString("N")[..10];
        var userId = (await TestServices.WithIdentityAsync(fx.Services, i => i.RegisterPatientAsync(new RegisterPatientRequest
        {
            FullName = $"Patient {tag}", Username = $"pat.{tag}", Email = $"pat.{tag}@example.com",
            DateOfBirth = new DateOnly(1990, 1, 1), Password = "Str0ngPassword", ConfirmPassword = "Str0ngPassword",
        }, default))).Value;
        fx.CurrentUser.UserId.Returns(userId);
        return userId;
    }

    private Task<AppointmentDto> BookAsync(Guid doctorId, DateTimeOffset startsAt, VisitType type = VisitType.InClinic) =>
        Send(new BookMyAppointmentCommand(new BookAppointmentRequest { DoctorId = doctorId, StartsAt = startsAt, Type = type, Reason = "Check-up" }));

    [Fact]
    public async Task Patient_books_an_open_slot_and_it_leaves_availability()
    {
        var doctor = await NewDoctorAsync();
        await SignInNewPatientAsync();
        var start = At(InDays(2), 10);

        var booked = await BookAsync(doctor.Id, start, VisitType.Telemedicine);

        booked.Should().BeEquivalentTo(new
        {
            DoctorId = doctor.Id, StartsAt = start, EndsAt = start.AddHours(1),
            Type = VisitType.Telemedicine, Status = VisitStatus.Scheduled, Reason = "Check-up",
        });
        var day = (await Send(new GetAvailabilityQuery(doctor.Id, InDays(2), 1))).Days.Single();
        day.Slots.Should().NotContain(s => s.StartsAt == start);
    }

    [Fact]
    public async Task Times_the_doctor_does_not_offer_are_rejected()
    {
        var doctor = await NewDoctorAsync();
        await SignInNewPatientAsync();

        await FluentActions.Awaiting(() => BookAsync(doctor.Id, At(InDays(2), 10).AddMinutes(15)))
            .Should().ThrowAsync<SlotTakenException>("10:15 is not a slot start");
        await FluentActions.Awaiting(() => BookAsync(doctor.Id, At(InDays(2), 20)))
            .Should().ThrowAsync<SlotTakenException>("20:00 is outside working hours");
        await FluentActions.Awaiting(() => BookAsync(doctor.Id, At(InDays(BookingLimits.BookingWindowDays + 2), 10)))
            .Should().ThrowAsync<Lifepoint.Domain.Common.DomainException>();
    }

    [Fact]
    public async Task The_second_patient_for_a_slot_gets_slot_taken()
    {
        var doctor = await NewDoctorAsync();
        var start = At(InDays(3), 9);
        await SignInNewPatientAsync();
        await BookAsync(doctor.Id, start);

        await SignInNewPatientAsync();
        var second = await FluentActions.Awaiting(() => BookAsync(doctor.Id, start)).Should().ThrowAsync<SlotTakenException>();
        second.Which.PatientConflict.Should().BeFalse();
    }

    [Fact]
    public async Task Racing_bookings_are_stopped_by_the_database()
    {
        var doctor = await NewDoctorAsync();
        var slot = new TimeSlot(At(InDays(4), 11), At(InDays(4), 12));
        await SignInNewPatientAsync();
        var patientA = await PatientIdAsync();
        await SignInNewPatientAsync();
        var patientB = await PatientIdAsync();

        // Both skip the availability check (as two simultaneous requests would); only one insert may win.
        var results = await Task.WhenAll(
            TryBookExactAsync(doctor.Id, patientA, slot),
            TryBookExactAsync(doctor.Id, patientB, slot));

        results.Count(ok => ok).Should().Be(1);
    }

    [Fact]
    public async Task A_patient_cannot_be_in_two_visits_at_once()
    {
        var first = await NewDoctorAsync();
        var second = await NewDoctorAsync();
        await SignInNewPatientAsync();
        var start = At(InDays(5), 14);
        await BookAsync(first.Id, start);

        var clash = await FluentActions.Awaiting(() => BookAsync(second.Id, start)).Should().ThrowAsync<SlotTakenException>();
        clash.Which.PatientConflict.Should().BeTrue();
    }

    [Fact]
    public async Task Cancelling_frees_the_slot_and_moves_the_visit_to_past()
    {
        var doctor = await NewDoctorAsync();
        await SignInNewPatientAsync();
        var start = At(InDays(6), 15);
        var booked = await BookAsync(doctor.Id, start);

        (await Send(new ListMyAppointmentsQuery(AppointmentScope.Upcoming))).Should().ContainSingle(a => a.Id == booked.Id);
        (await Send(new CancelMyAppointmentCommand(booked.Id))).Status.Should().Be(VisitStatus.Cancelled);

        (await Send(new ListMyAppointmentsQuery(AppointmentScope.Upcoming))).Should().BeEmpty();
        (await Send(new ListMyAppointmentsQuery(AppointmentScope.Past))).Should().ContainSingle(a => a.Id == booked.Id);
        (await Send(new GetAvailabilityQuery(doctor.Id, InDays(6), 1))).Days.Single().Slots.Should().Contain(s => s.StartsAt == start);
        await BookAsync(doctor.Id, start); // re-bookable: the exclusion constraints ignore cancelled visits
    }

    [Fact]
    public async Task Patients_cannot_see_or_cancel_each_others_visits()
    {
        var doctor = await NewDoctorAsync();
        await SignInNewPatientAsync();
        var theirs = await BookAsync(doctor.Id, At(InDays(7), 9));

        await SignInNewPatientAsync();
        await FluentActions.Awaiting(() => Send(new GetMyAppointmentQuery(theirs.Id))).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => Send(new CancelMyAppointmentCommand(theirs.Id))).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Profile_updates_name_phone_and_encrypted_history()
    {
        var userId = await SignInNewPatientAsync();

        var saved = await Send(new UpdateMyPatientProfileCommand(new UpdatePatientProfileRequest
        {
            FullName = "Ana Santos", DateOfBirth = new DateOnly(1988, 5, 4), PhoneNumber = "+63 917 555 0101", MedicalHistory = "Penicillin allergy",
        }));

        saved.Value!.Should().BeEquivalentTo(new { FullName = "Ana Santos", PhoneNumber = "+63 917 555 0101", MedicalHistory = "Penicillin allergy" });
        await using var db = fx.CreateContext();
        var raw = await db.Database.SqlQuery<string>($"""SELECT "MedicalHistoryEncrypted" AS "Value" FROM "Patients" WHERE "UserId" = {userId}""").SingleAsync();
        raw.Should().NotContain("Penicillin");
        (await db.Users.SingleAsync(u => u.Id == userId)).FullName.Should().Be("Ana Santos", "the account name follows the profile");
    }

    [Fact]
    public async Task Catalog_lists_only_bookable_specialties_and_doctors()
    {
        var name = $"Catalog-{Guid.NewGuid():N}"[..20];
        var doctor = await NewDoctorAsync(name);
        await SignInNewPatientAsync();

        (await Send(new ListBookableSpecialtiesQuery())).Should().ContainSingle(s => s.Name == name && s.DoctorCount == 1);
        (await Send(new ListBookableDoctorsQuery(doctor.SpecialtyId, null))).Should().ContainSingle(d => d.Id == doctor.Id);

        await Send(new SetDoctorActiveCommand(doctor.Id, false));
        (await Send(new ListBookableSpecialtiesQuery())).Should().NotContain(s => s.Name == name, "no active doctor left");
        (await Send(new ListBookableDoctorsQuery(doctor.SpecialtyId, null))).Should().BeEmpty();
    }

    private async Task<Guid> PatientIdAsync()
    {
        await using var db = fx.CreateContext();
        var userId = fx.CurrentUser.UserId!.Value;
        return await db.Patients.Where(p => p.UserId == userId).Select(p => p.Id).SingleAsync();
    }

    private async Task<bool> TryBookExactAsync(Guid doctorId, Guid patientId, TimeSlot slot)
    {
        try
        {
            await using var scope = fx.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppointmentBooker>().BookExactAsync(doctorId, patientId, slot, VisitType.InClinic, null, default);
            return true;
        }
        catch (SlotTakenException)
        {
            return false;
        }
    }
}
