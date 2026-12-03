using FluentAssertions;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Shared.FrontDesk;

namespace Lifepoint.UnitTests.Shared;

public class FrontDeskContractTests
{
    [Fact]
    public void Walk_in_needs_name_and_birth_date_only()
    {
        new SavePatientRequestValidator().Validate(new SavePatientRequest()).Errors.Select(e => e.PropertyName)
            .Should().BeEquivalentTo("FullName", "DateOfBirth");
        new SavePatientRequestValidator().Validate(new SavePatientRequest { FullName = "Lola", DateOfBirth = new DateOnly(1950, 1, 1) })
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void Desk_booking_needs_patient_doctor_and_time() =>
        new DeskBookingRequestValidator().Validate(new DeskBookingRequest()).Errors.Select(e => e.PropertyName)
            .Should().BeEquivalentTo("PatientId", "DoctorId", "StartsAt");

    [Fact]
    public void Urgent_walk_in_needs_only_the_patient() =>
        new UrgentWalkInRequestValidator().Validate(new UrgentWalkInRequest { PatientId = Guid.NewGuid() }).IsValid.Should().BeTrue();

    [Fact]
    public void Walk_in_record_has_no_account_and_trims_its_fields()
    {
        var patient = PatientProfile.WalkIn("  Lola Remedios ", new DateOnly(1950, 1, 1), " 0917 555 0000 ");

        patient.UserId.Should().BeNull();
        patient.FullName.Should().Be("Lola Remedios");
        patient.PhoneNumber.Should().Be("0917 555 0000");
    }

    [Fact]
    public void Check_in_marks_the_patient_ready_once()
    {
        var start = DateTimeOffset.UtcNow.AddHours(1);
        var appointment = Appointment.Book(Guid.NewGuid(), Guid.NewGuid(), new TimeSlot(start, start.AddMinutes(30)),
            AppointmentType.InClinic, null, DateTimeOffset.UtcNow);
        var arrived = DateTimeOffset.UtcNow;

        appointment.CheckIn(arrived);

        appointment.Status.Should().Be(AppointmentStatus.CheckedIn);
        appointment.PatientReadyAt.Should().Be(arrived);
    }
}
