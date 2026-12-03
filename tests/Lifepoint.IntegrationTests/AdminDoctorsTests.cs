using FluentAssertions;
using Lifepoint.Application;
using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Common;
using Lifepoint.Infrastructure;
using Lifepoint.Infrastructure.Persistence;
using Lifepoint.Shared.Admin;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

/// <summary>
/// Runs the admin commands and queries through the real MediatR pipeline, Identity and PostgreSQL.
/// Names are randomised per test because every test in the collection shares one database.
/// </summary>
[Collection(nameof(PostgresCollection))]
public sealed class AdminDoctorsTests(PostgresFixture fx) : IAsyncLifetime
{
    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{Lifepoint.Infrastructure.DependencyInjection.ConnectionStringName}"] = fx.ConnectionString,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(config, isDevelopment: true);
        services.AddSingleton(Substitute.For<ICurrentUser>());
        _services = services.BuildServiceProvider();

        await DatabaseInitializer.InitializeAsync(_services); // roles
    }

    public async Task DisposeAsync() => await _services.DisposeAsync();

    /// <summary>Each call gets a fresh scope (fresh DbContext), like separate HTTP requests.</summary>
    private async Task<T> Send<T>(IRequest<T> request)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    private async Task<T> WithIdentity<T>(Func<IIdentityService, Task<T>> action)
    {
        await using var scope = _services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IIdentityService>());
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..(prefix.Length + 13)];

    private async Task<SpecialtyDto> AddSpecialtyAsync(string? name = null) =>
        (await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = name ?? Unique("Spec") }))).Value!;

    private static CreateDoctorRequest NewDoctor(Guid specialtyId, string? name = null)
    {
        var tag = Guid.NewGuid().ToString("N")[..10];
        return new CreateDoctorRequest
        {
            FullName = name ?? $"Dr. {tag}",
            Username = $"doc.{tag}",
            Email = $"doc.{tag}@example.com",
            SpecialtyId = specialtyId,
            LicenseNumber = $"PRC-{tag}",
            Password = "Str0ngPassword",
            ConfirmPassword = "Str0ngPassword",
        };
    }

    [Fact]
    public async Task Specialty_names_are_unique_ignoring_case()
    {
        var name = Unique("Cardio");
        await AddSpecialtyAsync(name);

        var duplicate = await Send(new CreateSpecialtyCommand(new SaveSpecialtyRequest { Name = name.ToUpperInvariant() }));

        duplicate.Succeeded.Should().BeFalse();
        duplicate.Errors.Should().ContainSingle().Which.Should().Contain("already exists");
    }

    [Fact]
    public async Task Specialty_can_be_renamed_searched_and_deactivated()
    {
        var specialty = await AddSpecialtyAsync();
        var newName = Unique("Neuro");

        var renamed = await Send(new RenameSpecialtyCommand(specialty.Id, new SaveSpecialtyRequest { Name = $" {newName} " }));
        renamed.Value!.Name.Should().Be(newName);

        (await Send(new ListSpecialtiesQuery(newName.ToLowerInvariant(), false))).Should().ContainSingle(s => s.Id == specialty.Id);

        var deactivated = await Send(new SetSpecialtyActiveCommand(specialty.Id, false));
        deactivated.IsActive.Should().BeFalse();
        (await Send(new ListSpecialtiesQuery(newName, IncludeInactive: false))).Should().BeEmpty();
        (await Send(new ListSpecialtiesQuery(newName, IncludeInactive: true))).Should().ContainSingle();
    }

    [Fact]
    public async Task Renaming_onto_another_specialtys_name_is_rejected_but_keeping_your_own_is_fine()
    {
        var a = await AddSpecialtyAsync();
        var b = await AddSpecialtyAsync();

        (await Send(new RenameSpecialtyCommand(b.Id, new SaveSpecialtyRequest { Name = a.Name }))).Succeeded.Should().BeFalse();
        (await Send(new RenameSpecialtyCommand(b.Id, new SaveSpecialtyRequest { Name = b.Name.ToUpperInvariant() }))).Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Missing_records_raise_not_found()
    {
        await FluentActions.Awaiting(() => Send(new SetSpecialtyActiveCommand(Guid.NewGuid(), false)))
            .Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => Send(new GetDoctorQuery(Guid.NewGuid())))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Creating_a_doctor_creates_a_doctor_account_that_can_sign_in()
    {
        var specialty = await AddSpecialtyAsync();
        var request = NewDoctor(specialty.Id);

        var created = await Send(new CreateDoctorCommand(request));

        created.Succeeded.Should().BeTrue(string.Join(" ", created.Errors));
        created.Value!.Should().BeEquivalentTo(new
        {
            request.FullName,
            request.Username,
            request.Email,
            SpecialtyId = specialty.Id,
            SpecialtyName = specialty.Name,
            request.LicenseNumber,
            IsActive = true,
        });

        var login = await WithIdentity(i => i.LoginAsync(request.Username, request.Password, default));
        login.Succeeded.Should().BeTrue();
        login.Value!.Roles.Should().Equal("Doctor");
    }

    [Fact]
    public async Task Duplicate_license_inactive_specialty_and_taken_username_are_rejected()
    {
        var specialty = await AddSpecialtyAsync();
        var first = NewDoctor(specialty.Id);
        (await Send(new CreateDoctorCommand(first))).Succeeded.Should().BeTrue();

        var sameLicense = NewDoctor(specialty.Id);
        sameLicense.LicenseNumber = first.LicenseNumber.ToLowerInvariant();
        (await Send(new CreateDoctorCommand(sameLicense))).Errors.Should().ContainSingle().Which.Should().Contain("license number");

        var sameUsername = NewDoctor(specialty.Id);
        sameUsername.Username = first.Username;
        (await Send(new CreateDoctorCommand(sameUsername))).Succeeded.Should().BeFalse();

        var inactive = await AddSpecialtyAsync();
        await Send(new SetSpecialtyActiveCommand(inactive.Id, false));
        (await Send(new CreateDoctorCommand(NewDoctor(inactive.Id)))).Errors.Should().ContainSingle().Which.Should().Contain("inactive");
    }

    [Fact]
    public async Task Rejected_doctor_leaves_no_orphan_account()
    {
        var specialty = await AddSpecialtyAsync();
        var taken = NewDoctor(specialty.Id);
        (await Send(new CreateDoctorCommand(taken))).Succeeded.Should().BeTrue();

        var clash = NewDoctor(specialty.Id);
        clash.Email = taken.Email; // Identity rejects the duplicate email after the license check passes
        (await Send(new CreateDoctorCommand(clash))).Succeeded.Should().BeFalse();

        var login = await WithIdentity(i => i.LoginAsync(clash.Username, clash.Password, default));
        login.Succeeded.Should().BeFalse("no account should exist for a rejected doctor");
    }

    [Fact]
    public async Task Updating_a_doctor_changes_profile_and_account()
    {
        var oldSpecialty = await AddSpecialtyAsync();
        var newSpecialty = await AddSpecialtyAsync();
        var doctor = (await Send(new CreateDoctorCommand(NewDoctor(oldSpecialty.Id)))).Value!;
        var email = $"new.{Guid.NewGuid():N}@example.com";

        var updated = await Send(new UpdateDoctorCommand(doctor.Id, new UpdateDoctorRequest
        {
            FullName = "Dr. Updated Name",
            Email = email,
            SpecialtyId = newSpecialty.Id,
            LicenseNumber = doctor.LicenseNumber + "-B",
        }));

        updated.Succeeded.Should().BeTrue(string.Join(" ", updated.Errors));
        var reloaded = await Send(new GetDoctorQuery(doctor.Id));
        reloaded.Should().BeEquivalentTo(new
        {
            FullName = "Dr. Updated Name",
            Email = email,
            SpecialtyId = newSpecialty.Id,
            SpecialtyName = newSpecialty.Name,
            LicenseNumber = doctor.LicenseNumber + "-B",
            doctor.Username,
        });
    }

    [Fact]
    public async Task Doctor_can_keep_a_specialty_that_was_deactivated_after_assignment()
    {
        var specialty = await AddSpecialtyAsync();
        var doctor = (await Send(new CreateDoctorCommand(NewDoctor(specialty.Id)))).Value!;
        await Send(new SetSpecialtyActiveCommand(specialty.Id, false));

        var updated = await Send(new UpdateDoctorCommand(doctor.Id, new UpdateDoctorRequest
        {
            FullName = doctor.FullName,
            Email = doctor.Email,
            SpecialtyId = specialty.Id,
            LicenseNumber = doctor.LicenseNumber,
        }));

        updated.Succeeded.Should().BeTrue(string.Join(" ", updated.Errors));
    }

    [Fact]
    public async Task Deactivated_doctor_cannot_sign_in_until_reactivated()
    {
        var specialty = await AddSpecialtyAsync();
        var request = NewDoctor(specialty.Id);
        var doctor = (await Send(new CreateDoctorCommand(request))).Value!;

        (await Send(new SetDoctorActiveCommand(doctor.Id, false))).IsActive.Should().BeFalse();
        var blocked = await WithIdentity(i => i.LoginAsync(request.Username, request.Password, default));
        blocked.Succeeded.Should().BeFalse();
        blocked.Errors.Should().ContainSingle().Which.Should().Contain("deactivated");

        (await Send(new SetDoctorActiveCommand(doctor.Id, true))).IsActive.Should().BeTrue();
        (await WithIdentity(i => i.LoginAsync(request.Username, request.Password, default))).Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Doctor_list_searches_filters_and_pages()
    {
        var specialty = await AddSpecialtyAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        for (var i = 1; i <= 3; i++)
            await Send(new CreateDoctorCommand(NewDoctor(specialty.Id, $"Dr. {tag} {i}")));
        var other = (await Send(new CreateDoctorCommand(NewDoctor(specialty.Id, $"Dr. {tag} 4")))).Value!;
        await Send(new SetDoctorActiveCommand(other.Id, false));

        var page1 = await Send(new ListDoctorsQuery(tag.ToUpperInvariant(), specialty.Id, false, Page: 1, PageSize: 2));
        page1.Total.Should().Be(3);
        page1.PageCount.Should().Be(2);
        page1.Items.Select(d => d.FullName).Should().Equal($"Dr. {tag} 1", $"Dr. {tag} 2");
        page1.Items.Should().OnlyContain(d => d.Username.StartsWith("doc.") && d.Email.Contains('@'));

        var page2 = await Send(new ListDoctorsQuery(tag, specialty.Id, false, Page: 2, PageSize: 2));
        page2.Items.Select(d => d.FullName).Should().Equal($"Dr. {tag} 3");

        (await Send(new ListDoctorsQuery(tag, null, IncludeInactive: true, 1, 10))).Total.Should().Be(4);
        (await Send(new ListDoctorsQuery(specialty.Name, null, true, 1, 10))).Total.Should().Be(4, "search also matches the specialty name");
        (await Send(new ListDoctorsQuery(tag, Guid.NewGuid(), true, 1, 10))).Total.Should().Be(0);
    }
}
