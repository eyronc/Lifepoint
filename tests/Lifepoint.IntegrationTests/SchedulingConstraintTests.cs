using Lifepoint.Application.Common;
using FluentAssertions;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Infrastructure.Identity;
using Lifepoint.Infrastructure.Persistence;
using Lifepoint.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lifepoint.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class SchedulingConstraintTests(PostgresFixture fx)
{
    private static readonly DateTimeOffset Booked = DateTimeOffset.UtcNow.AddDays(7).Date.AddHours(9);

    private async Task<(Guid DoctorId, Guid PatientA, Guid PatientB)> SeedAsync()
    {
        await using var db = fx.CreateContext();
        var specialty = new Specialty($"Cardiology-{Guid.NewGuid():N}");
        var users = Enumerable.Range(0, 3).Select(i => new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = $"u{Guid.NewGuid():N}",
            FullName = $"User {i}",
        }).ToArray();
        var doctor = new DoctorProfile(users[0].Id, "Dr. Santos", specialty.Id, $"LIC-{Guid.NewGuid():N}");
        var patientA = new PatientProfile(users[1].Id, "Ana", new DateOnly(1990, 1, 1));
        var patientB = new PatientProfile(users[2].Id, "Ben", new DateOnly(1985, 6, 1));

        db.Users.AddRange(users);
        db.AddRange(specialty, doctor, patientA, patientB);
        await db.SaveChangesAsync();
        return (doctor.Id, patientA.Id, patientB.Id);
    }

    private static Appointment Book(Guid doctor, Guid patient, int startMinute, int endMinute) =>
        Appointment.Book(doctor, patient, new TimeSlot(Booked.AddMinutes(startMinute), Booked.AddMinutes(endMinute)),
            AppointmentType.InClinic, null, DateTimeOffset.UtcNow);

    private async Task SaveAsync(Appointment appointment)
    {
        await using var db = fx.CreateContext();
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Database_rejects_overlapping_booking_for_same_doctor()
    {
        var (doctor, a, b) = await SeedAsync();
        await SaveAsync(Book(doctor, a, 0, 30));

        var act = () => SaveAsync(Book(doctor, b, 15, 45));

        var taken = (await act.Should().ThrowAsync<SlotTakenException>()).Which;
        taken.PatientConflict.Should().BeFalse();
        var ex = taken.InnerException.Should().BeOfType<DbUpdateException>().Subject.InnerException
            .Should().BeOfType<PostgresException>().Subject;
        ex.SqlState.Should().Be(PostgresErrorCodes.ExclusionViolation);
        ex.ConstraintName.Should().Be(AppointmentConstraints.DoctorNoOverlap);
    }

    [Fact]
    public async Task Database_rejects_patient_double_booking_across_doctors()
    {
        var (doctor1, patient, _) = await SeedAsync();
        var (doctor2, _, _) = await SeedAsync();
        await SaveAsync(Book(doctor1, patient, 0, 30));

        var act = () => SaveAsync(Book(doctor2, patient, 10, 40));

        var taken = (await act.Should().ThrowAsync<SlotTakenException>()).Which;
        taken.PatientConflict.Should().BeTrue();
        taken.InnerException!.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(AppointmentConstraints.PatientNoOverlap);
    }

    [Fact]
    public async Task Back_to_back_and_cancelled_slots_do_not_block()
    {
        var (doctor, a, b) = await SeedAsync();
        await SaveAsync(Book(doctor, a, 0, 30));
        await SaveAsync(Book(doctor, b, 30, 60));

        var cancelled = Book(doctor, a, 60, 90);
        cancelled.Cancel();
        await SaveAsync(cancelled);

        await FluentActions.Awaiting(() => SaveAsync(Book(doctor, b, 60, 90))).Should().NotThrowAsync();
    }

    [Fact]
    public async Task Medical_history_is_encrypted_at_rest_and_changes_are_audited()
    {
        await using var db = fx.CreateContext();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = $"u{Guid.NewGuid():N}", FullName = "Cara" };
        var patient = new PatientProfile(user.Id, "Cara", new DateOnly(1979, 3, 3)) { MedicalHistory = "Asthma since childhood" };
        db.Users.Add(user);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var raw = await db.Database
            .SqlQuery<string>($"""SELECT "MedicalHistoryEncrypted" AS "Value" FROM "Patients" WHERE "Id" = {patient.Id}""")
            .SingleAsync();
        raw.Should().NotContain("Asthma");

        await using var fresh = fx.CreateContext();
        (await fresh.Patients.SingleAsync(p => p.Id == patient.Id)).MedicalHistory.Should().Be("Asthma since childhood");

        var audit = await fresh.AuditTrail.Where(a => a.EntityId == patient.Id.ToString()).ToListAsync();
        audit.Should().ContainSingle(a => a.Action == AuditAction.Create && a.UserId == fx.ActingUserId);
    }
}
