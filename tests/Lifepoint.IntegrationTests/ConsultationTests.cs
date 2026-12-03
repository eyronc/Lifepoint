using System.Text;
using FluentAssertions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Booking;
using Lifepoint.Application.Clinical;
using Lifepoint.Application.Common;
using Lifepoint.Application.FrontDesk;
using Lifepoint.Application.Scheduling;
using Lifepoint.Domain.Common;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Clinical;
using Lifepoint.Shared.FrontDesk;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class ConsultationTests(PostgresFixture fx)
{
    private static readonly ClinicTime Clinic = new();

    private Task<T> Send<T>(IRequest<T> request) => TestServices.SendAsync(fx.Services, request);

    private void SignIn(Guid userId) => fx.CurrentUser.UserId.Returns(userId);

    private async Task<(DoctorDto Doctor, Guid UserId)> NewDoctorAsync()
    {
        var specialty = (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = $"Spec-{Guid.NewGuid():N}"[..17] }))).Value!;
        var tag = Guid.NewGuid().ToString("N")[..10];
        var doctor = (await Send(new CreateDoctorCommand(new CreateDoctorRequest
        {
            FullName = $"Dr. {tag}", Username = $"doc.{tag}", Email = $"doc.{tag}@example.com",
            SpecialtyId = specialty.Id, LicenseNumber = $"PRC-{tag}", Password = "Str0ngPassword", ConfirmPassword = "Str0ngPassword",
        }))).Value!;
        await Send(new SaveWeeklyHoursCommand(doctor.Id, new SaveWeeklyHoursRequest
        {
            Hours = Enum.GetValues<DayOfWeek>().Select(d => new WeeklyHoursItem { Day = d, Start = new(0, 0), End = new(23, 55), SlotMinutes = 5 }).ToList(),
        }));
        var userId = (await TestServices.WithIdentityAsync(fx.Services, i => i.LoginAsync(doctor.Username, "Str0ngPassword", default))).Value!.UserId;
        return (doctor, userId);
    }

    private async Task<(Guid PatientId, Guid UserId)> NewOnlinePatientAsync()
    {
        var tag = Guid.NewGuid().ToString("N")[..10];
        var userId = (await TestServices.WithIdentityAsync(fx.Services, i => i.RegisterPatientAsync(new RegisterPatientRequest
        {
            FullName = $"Patient {tag}", Username = $"pat.{tag}", Email = $"pat.{tag}@example.com",
            DateOfBirth = new DateOnly(1988, 5, 4), Password = "Str0ngPassword", ConfirmPassword = "Str0ngPassword",
        }, default))).Value;
        await using var db = fx.CreateContext();
        return (await db.Patients.Where(p => p.UserId == userId).Select(p => p.Id).SingleAsync(), userId);
    }

    /// <summary>A visit later today for the patient, booked at the desk.</summary>
    private async Task<AppointmentDto> BookTodayAsync(Guid doctorId, Guid patientId)
    {
        var slot = (await Send(new GetAvailabilityQuery(doctorId, null, 1))).Days.Single().Slots.First();
        return await Send(new DeskBookCommand(new DeskBookingRequest { PatientId = patientId, DoctorId = doctorId, StartsAt = slot.StartsAt, Reason = "Cough" }));
    }

    private static SaveSoapNoteRequest Note(string assessment = "Acute bronchitis", string plan = "Rest, fluids, antibiotics") =>
        new() { Subjective = "Cough for 5 days", Objective = "T 37.9 C, wheeze", Assessment = assessment, Plan = plan };

    private static SavePrescriptionRequest Rx() => new()
    {
        Items =
        [
            new() { Drug = "Amoxicillin", Dosage = "500 mg", Frequency = "3 times a day", Duration = "7 days", Instructions = "After meals" },
            new() { Drug = "Paracetamol", Dosage = "500 mg", Frequency = "As needed", Duration = "3 days" },
        ],
    };

    [Fact]
    public async Task Full_visit_from_check_in_to_official_prescription()
    {
        var (doctor, doctorUser) = await NewDoctorAsync();
        var (patientId, patientUser) = await NewOnlinePatientAsync();
        var visit = await BookTodayAsync(doctor.Id, patientId);

        SignIn(doctorUser);
        (await Send(new GetMyDayQuery(null))).Should().ContainSingle(a => a.Id == visit.Id);
        await FluentActions.Awaiting(() => Send(new StartVisitCommand(visit.Id)))
            .Should().ThrowAsync<DomainException>().WithMessage("*checked in*");

        await Send(new DeskAppointmentActionCommand(visit.Id, DeskAction.CheckIn));
        (await Send(new StartVisitCommand(visit.Id))).Appointment.Status.Should().Be(VisitStatus.InProgress);
        await Send(new SaveSoapNoteCommand(visit.Id, Note()));
        var saved = await Send(new SavePrescriptionCommand(visit.Id, Rx()));
        saved.Prescription!.Items.Select(i => i.Drug).Should().Equal("Amoxicillin", "Paracetamol");

        var done = await Send(new CompleteVisitCommand(visit.Id));
        done.Appointment.Status.Should().Be(VisitStatus.Completed);
        done.Note!.Assessment.Should().Be("Acute bronchitis");

        await FluentActions.Awaiting(() => Send(new SaveSoapNoteCommand(visit.Id, Note("Changed"))))
            .Should().ThrowAsync<DomainException>().WithMessage("*final*");

        SignIn(patientUser);
        var summary = await Send(new GetMyVisitSummaryQuery(visit.Id));
        summary.Plan.Should().Be("Rest, fluids, antibiotics");
        summary.Prescription!.Items.Should().HaveCount(2);
        var pdf = await Send(new GetPrescriptionPdfQuery(visit.Id));
        Encoding.ASCII.GetString(pdf.Content, 0, 5).Should().Be("%PDF-");
        pdf.FileName.Should().StartWith("lifepoint-prescription-RX-");

        SignIn(doctorUser);
        (await Send(new GetPrescriptionPdfQuery(visit.Id))).Content.Should().NotBeEmpty("the prescribing doctor may print it too");
    }

    [Fact]
    public async Task A_visit_cannot_be_completed_without_assessment_and_plan()
    {
        var (doctor, doctorUser) = await NewDoctorAsync();
        var (patientId, _) = await NewOnlinePatientAsync();
        var visit = await BookTodayAsync(doctor.Id, patientId);
        await Send(new DeskAppointmentActionCommand(visit.Id, DeskAction.CheckIn));
        SignIn(doctorUser);
        await Send(new StartVisitCommand(visit.Id));

        await FluentActions.Awaiting(() => Send(new CompleteVisitCommand(visit.Id))).Should().ThrowAsync<DomainException>();
        await Send(new SaveSoapNoteCommand(visit.Id, Note(plan: " ")));
        await FluentActions.Awaiting(() => Send(new CompleteVisitCommand(visit.Id))).Should().ThrowAsync<DomainException>();

        await Send(new SaveSoapNoteCommand(visit.Id, Note()));
        (await Send(new CompleteVisitCommand(visit.Id))).Prescription.Should().BeNull("a visit may end without medicines");
    }

    [Fact]
    public async Task Clearing_the_prescription_removes_it()
    {
        var (doctor, doctorUser) = await NewDoctorAsync();
        var (patientId, _) = await NewOnlinePatientAsync();
        var visit = await BookTodayAsync(doctor.Id, patientId);
        await Send(new DeskAppointmentActionCommand(visit.Id, DeskAction.CheckIn));
        SignIn(doctorUser);
        await Send(new StartVisitCommand(visit.Id));
        await Send(new SavePrescriptionCommand(visit.Id, Rx()));

        (await Send(new SavePrescriptionCommand(visit.Id, new SavePrescriptionRequest()))).Prescription.Should().BeNull();
    }

    [Fact]
    public async Task Video_visit_starts_after_the_patient_says_they_are_ready_online()
    {
        var (doctor, doctorUser) = await NewDoctorAsync();
        var (_, patientUser) = await NewOnlinePatientAsync();
        var (_, otherPatientUser) = await NewOnlinePatientAsync();
        var slot = (await Send(new GetAvailabilityQuery(doctor.Id, null, 1))).Days.Single().Slots.First();

        SignIn(patientUser);
        var visit = await Send(new BookMyAppointmentCommand(new BookAppointmentRequest
        {
            DoctorId = doctor.Id, StartsAt = slot.StartsAt, Type = VisitType.Telemedicine, Reason = "Rash follow-up",
        }));

        SignIn(otherPatientUser);
        await FluentActions.Awaiting(() => Send(new JoinWaitingRoomCommand(visit.Id))).Should().ThrowAsync<NotFoundException>();

        SignIn(doctorUser);
        await FluentActions.Awaiting(() => Send(new StartVisitCommand(visit.Id)))
            .Should().ThrowAsync<DomainException>().WithMessage("*waiting room*");

        SignIn(patientUser);
        var ready = await Send(new JoinWaitingRoomCommand(visit.Id));
        ready.Status.Should().Be(VisitStatus.CheckedIn);
        ready.PatientReady.Should().BeTrue();
        (await Send(new JoinWaitingRoomCommand(visit.Id))).Status.Should().Be(VisitStatus.CheckedIn, "rejoining from another tab is fine");

        SignIn(doctorUser);
        (await Send(new GetMyDayQuery(null))).Single(a => a.Id == visit.Id).PatientReady.Should().BeTrue();
        (await Send(new StartVisitCommand(visit.Id))).Appointment.Status.Should().Be(VisitStatus.InProgress);

        SignIn(patientUser);
        (await Send(new JoinWaitingRoomCommand(visit.Id))).Status.Should().Be(VisitStatus.InProgress, "a dropped call can be rejoined");
    }

    [Fact]
    public async Task Clinic_visits_cannot_check_in_online()
    {
        var (doctor, _) = await NewDoctorAsync();
        var (patientId, patientUser) = await NewOnlinePatientAsync();
        var visit = await BookTodayAsync(doctor.Id, patientId);

        SignIn(patientUser);
        await FluentActions.Awaiting(() => Send(new JoinWaitingRoomCommand(visit.Id)))
            .Should().ThrowAsync<DomainException>().WithMessage("*front desk*");
    }

    [Fact]
    public async Task Doctors_and_patients_only_reach_their_own_visits()
    {
        var (doctor, doctorUser) = await NewDoctorAsync();
        var (_, otherDoctorUser) = await NewDoctorAsync();
        var (patientId, _) = await NewOnlinePatientAsync();
        var (_, otherPatientUser) = await NewOnlinePatientAsync();
        var visit = await BookTodayAsync(doctor.Id, patientId);
        await Send(new DeskAppointmentActionCommand(visit.Id, DeskAction.CheckIn));
        SignIn(doctorUser);
        await Send(new StartVisitCommand(visit.Id));
        await Send(new SaveSoapNoteCommand(visit.Id, Note()));
        await Send(new SavePrescriptionCommand(visit.Id, Rx()));
        await Send(new CompleteVisitCommand(visit.Id));

        SignIn(otherDoctorUser);
        await FluentActions.Awaiting(() => Send(new GetConsultationQuery(visit.Id))).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => Send(new GetPrescriptionPdfQuery(visit.Id))).Should().ThrowAsync<NotFoundException>();

        SignIn(otherPatientUser);
        await FluentActions.Awaiting(() => Send(new GetMyVisitSummaryQuery(visit.Id))).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => Send(new GetPrescriptionPdfQuery(visit.Id))).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Prescriptions_are_not_official_until_the_visit_is_completed_and_every_change_is_audited()
    {
        var (doctor, doctorUser) = await NewDoctorAsync();
        var (patientId, patientUser) = await NewOnlinePatientAsync();
        var visit = await BookTodayAsync(doctor.Id, patientId);
        await Send(new DeskAppointmentActionCommand(visit.Id, DeskAction.CheckIn));
        SignIn(doctorUser);
        await Send(new StartVisitCommand(visit.Id));
        await Send(new SaveSoapNoteCommand(visit.Id, Note()));
        await Send(new SavePrescriptionCommand(visit.Id, Rx()));

        SignIn(patientUser);
        await FluentActions.Awaiting(() => Send(new GetPrescriptionPdfQuery(visit.Id))).Should().ThrowAsync<NotFoundException>();
        (await Send(new GetMyVisitSummaryQuery(visit.Id))).Plan.Should().BeNull("notes stay private until the visit is completed");

        await using var db = fx.CreateContext();
        var audited = await db.AuditTrail.Where(e => e.UserId == doctorUser).Select(e => e.EntityName).Distinct().ToListAsync();
        audited.Should().Contain(["Appointment", "ClinicalNote", "Prescription"]);
    }
}
