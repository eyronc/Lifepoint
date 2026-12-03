using System.Text.Json;
using FluentAssertions;
using Lifepoint.Domain.Enums;
using Lifepoint.Shared;
using Lifepoint.Shared.Booking;
using Microsoft.Extensions.Time.Testing;

namespace Lifepoint.UnitTests.Shared;

public class BookingContractTests
{
    [Fact]
    public void Shared_visit_enums_mirror_the_domain_enums_name_for_name_and_in_order()
    {
        // AppointmentProjection maps between these by name.
        Enum.GetNames<VisitType>().Should().Equal(Enum.GetNames<AppointmentType>());
        Enum.GetNames<VisitStatus>().Should().Equal(Enum.GetNames<AppointmentStatus>());
        Enum.GetValues<VisitStatus>().Select(v => (int)v).Should().Equal(Enum.GetValues<AppointmentStatus>().Select(v => (int)v));
    }

    [Fact]
    public void Enums_travel_as_names_in_json()
    {
        var json = JsonSerializer.Serialize(new BookAppointmentRequest { Type = VisitType.Telemedicine }, LifepointJson.Options);

        json.Should().Contain("\"type\":\"Telemedicine\"");
        JsonSerializer.Deserialize<BookAppointmentRequest>(json, LifepointJson.Options)!.Type.Should().Be(VisitType.Telemedicine);
    }

    [Fact]
    public void Booking_needs_a_doctor_and_a_time()
    {
        var result = new BookAppointmentRequestValidator().Validate(new BookAppointmentRequest());

        result.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo("DoctorId", "StartsAt");
    }

    [Fact]
    public void Booking_reason_is_limited()
    {
        var request = new BookAppointmentRequest
        {
            DoctorId = Guid.NewGuid(),
            StartsAt = DateTimeOffset.UtcNow.AddDays(1),
            Reason = new string('x', BookingLimits.ReasonMaxLength + 1),
        };

        new BookAppointmentRequestValidator().Validate(request).Errors.Should().ContainSingle(e => e.PropertyName == "Reason");
    }

    [Theory]
    [InlineData("+63 (917) 555-0101", true)]
    [InlineData("call me maybe", false)]
    public void Profile_phone_allows_only_phone_characters(string phone, bool valid)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var request = new UpdatePatientProfileRequest { FullName = "Ana", DateOfBirth = new DateOnly(1990, 1, 1), PhoneNumber = phone };

        new UpdatePatientProfileRequestValidator(clock).Validate(request).IsValid.Should().Be(valid);
    }

    [Fact]
    public void Profile_birth_date_cannot_be_in_the_future()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var request = new UpdatePatientProfileRequest { FullName = "Ana", DateOfBirth = new DateOnly(2027, 1, 2) };

        new UpdatePatientProfileRequestValidator(clock).Validate(request).Errors
            .Should().ContainSingle(e => e.ErrorMessage == "Date of birth cannot be in the future.");
    }

    private static readonly DateTimeOffset VisitStart = new(2027, 1, 4, 9, 0, 0, TimeSpan.Zero);

    private static AppointmentDto Visit(VisitType type, VisitStatus status) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Dr. Cruz", "Pediatrics", Guid.NewGuid(), "Ana", VisitStart, VisitStart.AddMinutes(30),
        type, status, null, false, status != VisitStatus.Scheduled);

    [Theory]
    [InlineData(VisitStatus.Scheduled, -16, false)]
    [InlineData(VisitStatus.Scheduled, -15, true)]
    [InlineData(VisitStatus.Scheduled, 29, true)]
    [InlineData(VisitStatus.Scheduled, 30, false)]
    [InlineData(VisitStatus.CheckedIn, 45, true)]   // a running-late doctor can still be on the call
    [InlineData(VisitStatus.InProgress, 45, true)]
    [InlineData(VisitStatus.Completed, 0, false)]
    [InlineData(VisitStatus.Cancelled, 0, false)]
    public void Patients_can_join_a_video_visit_from_15_minutes_before_until_it_closes(VisitStatus status, int minutesFromStart, bool expected) =>
        VideoVisits.CanJoin(Visit(VisitType.Telemedicine, status), VisitStart.AddMinutes(minutesFromStart)).Should().Be(expected);

    [Fact]
    public void Clinic_visits_have_no_video_call() =>
        VideoVisits.CanJoin(Visit(VisitType.InClinic, VisitStatus.CheckedIn), VisitStart).Should().BeFalse();
}
