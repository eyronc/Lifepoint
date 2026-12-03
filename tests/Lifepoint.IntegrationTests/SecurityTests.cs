using System.Security.Claims;
using FluentAssertions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Clinical;
using Lifepoint.Application.Common;
using Lifepoint.Application.FrontDesk;
using Lifepoint.Application.Scheduling;
using Lifepoint.Domain.Enums;
using Lifepoint.Infrastructure.Identity;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Clinical;
using Lifepoint.Shared.FrontDesk;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class SecurityTests(PostgresFixture fx)
{
    private const string Password = "Str0ngPassword";

    private Task<T> Send<T>(IRequest<T> request) => TestServices.SendAsync(fx.Services, request);

    private void SignIn(Guid userId) => fx.CurrentUser.UserId.Returns(userId);

    private async Task<DoctorDto> NewDoctorAsync()
    {
        var specialty = (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = $"Spec-{Guid.NewGuid():N}"[..17] }))).Value!;
        var tag = Guid.NewGuid().ToString("N")[..10];
        var doctor = (await Send(new CreateDoctorCommand(new CreateDoctorRequest
        {
            FullName = $"Dr. {tag}", Username = $"doc.{tag}", Email = $"doc.{tag}@example.com",
            SpecialtyId = specialty.Id, LicenseNumber = $"PRC-{tag}", Password = Password, ConfirmPassword = Password,
        }))).Value!;
        await Send(new SaveWeeklyHoursCommand(doctor.Id, new SaveWeeklyHoursRequest
        {
            Hours = Enum.GetValues<DayOfWeek>().Select(d => new WeeklyHoursItem { Day = d, Start = new(0, 0), End = new(23, 55), SlotMinutes = 5 }).ToList(),
        }));
        return doctor;
    }

    private async Task<LoginResponse> LoginAsync(string username) =>
        (await TestServices.WithIdentityAsync(fx.Services, i => i.LoginAsync(username, Password, default))).Value!;

    /// <summary>What the API's JWT handler hands to the validator after checking the signature.</summary>
    private static ClaimsPrincipal Principal(string token) =>
        new(new ClaimsIdentity(new JsonWebTokenHandler().ReadJsonWebToken(token).Claims, "Bearer"));

    private async Task<bool> IsCurrentAsync(string token)
    {
        await using var scope = fx.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SessionValidator>().IsCurrentAsync(Principal(token), default);
    }

    [Fact]
    public async Task Deactivating_an_account_revokes_tokens_it_already_holds()
    {
        var doctor = await NewDoctorAsync();
        var token = (await LoginAsync(doctor.Username)).AccessToken;
        (await IsCurrentAsync(token)).Should().BeTrue();

        await Send(new SetDoctorActiveCommand(doctor.Id, false));
        (await IsCurrentAsync(token)).Should().BeFalse("the doctor was deactivated after signing in");

        await Send(new SetDoctorActiveCommand(doctor.Id, true));
        (await IsCurrentAsync(token)).Should().BeFalse("reactivating doesn't bring old sessions back");
        (await IsCurrentAsync((await LoginAsync(doctor.Username)).AccessToken)).Should().BeTrue("a fresh sign-in works again");
    }

    [Fact]
    public async Task Tokens_without_a_stamp_or_for_unknown_users_are_rejected()
    {
        var doctor = await NewDoctorAsync();
        var token = (await LoginAsync(doctor.Username)).AccessToken;
        var claims = Principal(token).Claims.ToList();

        var noStamp = new ClaimsPrincipal(new ClaimsIdentity(claims.Where(c => c.Type != JwtTokenIssuer.SecurityStampClaim), "Bearer"));
        var stranger = new ClaimsPrincipal(new ClaimsIdentity(
            claims.Select(c => c.Type == JwtRegisteredClaimNames.Sub ? new Claim(c.Type, Guid.NewGuid().ToString()) : c), "Bearer"));

        await using var scope = fx.Services.CreateAsyncScope();
        var validator = scope.ServiceProvider.GetRequiredService<SessionValidator>();
        (await validator.IsCurrentAsync(noStamp, default)).Should().BeFalse();
        (await validator.IsCurrentAsync(stranger, default)).Should().BeFalse();
    }

    [Fact]
    public async Task Staff_reads_of_health_records_are_audited_but_patients_reading_their_own_are_not()
    {
        var doctor = await NewDoctorAsync();
        var doctorUser = (await LoginAsync(doctor.Username)).UserId;
        var tag = Guid.NewGuid().ToString("N")[..10];
        var patientUser = (await TestServices.WithIdentityAsync(fx.Services, i => i.RegisterPatientAsync(new RegisterPatientRequest
        {
            FullName = $"Patient {tag}", Username = $"pat.{tag}", Email = $"pat.{tag}@example.com",
            DateOfBirth = new DateOnly(1980, 2, 3), Password = Password, ConfirmPassword = Password,
        }, default))).Value;
        Guid patientId;
        await using (var db = fx.CreateContext())
            patientId = await db.Patients.Where(p => p.UserId == patientUser).Select(p => p.Id).SingleAsync();

        var slot = (await Send(new GetAvailabilityQuery(doctor.Id, null, 1))).Days.Single().Slots.First();
        var visit = await Send(new DeskBookCommand(new DeskBookingRequest { PatientId = patientId, DoctorId = doctor.Id, StartsAt = slot.StartsAt }));
        await Send(new DeskAppointmentActionCommand(visit.Id, DeskAction.CheckIn));

        var deskUser = Guid.NewGuid();
        SignIn(deskUser);
        await Send(new GetPatientRecordQuery(patientId));

        SignIn(doctorUser);
        await Send(new GetConsultationQuery(visit.Id));
        await Send(new StartVisitCommand(visit.Id));
        await Send(new SaveSoapNoteCommand(visit.Id, new SaveSoapNoteRequest { Assessment = "Sprain", Plan = "Rest" }));
        await Send(new SavePrescriptionCommand(visit.Id, new SavePrescriptionRequest
        {
            Items = [new() { Drug = "Ibuprofen", Dosage = "400 mg", Frequency = "Twice a day", Duration = "5 days" }],
        }));
        await Send(new CompleteVisitCommand(visit.Id));
        await Send(new GetPrescriptionPdfQuery(visit.Id));

        SignIn(patientUser);
        await Send(new GetPrescriptionPdfQuery(visit.Id));

        await using var check = fx.CreateContext();
        var prescriptionId = (await check.Prescriptions.SingleAsync(p => p.AppointmentId == visit.Id)).Id.ToString();
        var reads = await check.AuditTrail.AsNoTracking()
            .Where(a => a.Action == AuditAction.Read && (a.EntityId == patientId.ToString() || a.EntityId == prescriptionId))
            .OrderBy(a => a.Id)
            .Select(a => new { a.UserId, a.EntityName, a.ChangedProperties })
            .ToListAsync();

        reads.Should().BeEquivalentTo(new[]
        {
            new { UserId = (Guid?)deskUser, EntityName = PhiReadAudit.Patient, ChangedProperties = (string?)PhiReadAudit.DeskRecordFields },
            new { UserId = (Guid?)doctorUser, EntityName = PhiReadAudit.Patient, ChangedProperties = (string?)PhiReadAudit.ChartFields },
            new { UserId = (Guid?)doctorUser, EntityName = PhiReadAudit.Prescription, ChangedProperties = (string?)PhiReadAudit.PrescriptionFields },
        }, o => o.WithStrictOrdering(), "the patient's own download is not logged");
    }
}

[Collection(nameof(PostgresCollection))]
public sealed class SeedAdminTests(PostgresFixture fx)
{
    [Fact]
    public async Task Blank_optional_seed_values_fall_back_instead_of_blocking_the_admin()
    {
        // What deploy/compose.yaml passes when SEED_ADMIN_EMAIL is left empty in deploy/.env.
        var username = $"seed.{Guid.NewGuid():N}"[..20];
        await using var services = await TestServices.BuildAsync(fx.ConnectionString, fx.CurrentUser, new Dictionary<string, string?>
        {
            ["SeedAdmin:Username"] = username,
            ["SeedAdmin:Password"] = "Str0ngPassword",
            ["SeedAdmin:Email"] = "",
            ["SeedAdmin:FullName"] = " ",
        });

        var login = await TestServices.WithIdentityAsync(services, i => i.LoginAsync(username, "Str0ngPassword", default));

        login.Succeeded.Should().BeTrue();
        login.Value!.Roles.Should().Contain(Roles.Admin);
        login.Value.FullName.Should().Be("Lifepoint Administrator");
    }
}

[Collection(nameof(PostgresCollection))]
public sealed class StartupInitializationTests(PostgresFixture fx)
{
    [Fact]
    public async Task Several_instances_starting_at_once_initialise_the_database_without_clashing()
    {
        // Four API replicas booting together, all told to create the same first admin.
        var username = $"boot.{Guid.NewGuid():N}"[..20];
        var settings = new Dictionary<string, string?>
        {
            ["SeedAdmin:Username"] = username,
            ["SeedAdmin:Password"] = "Str0ngPassword",
        };
        var instances = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => TestServices.BuildAsync(fx.ConnectionString, fx.CurrentUser, settings)));
        try
        {
            await Task.WhenAll(instances.Select(s => Lifepoint.Infrastructure.Persistence.DatabaseInitializer.InitializeAsync(s)));

            await using var db = fx.CreateContext();
            (await db.Users.CountAsync(u => u.UserName == username)).Should().Be(1);
            (await db.Roles.CountAsync()).Should().Be(Roles.All.Count);
        }
        finally
        {
            foreach (var s in instances) await s.DisposeAsync();
        }
    }
}
