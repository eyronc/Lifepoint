using FluentAssertions;
using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Admin;
using Lifepoint.Application.Common;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Lifepoint.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class AdminStaffTests(PostgresFixture fx) : IAsyncLifetime
{
    private ServiceProvider _services = null!;

    public async Task InitializeAsync() => _services = await TestServices.BuildAsync(fx);

    public async Task DisposeAsync() => await _services.DisposeAsync();

    private Task<T> Send<T>(IRequest<T> request) => TestServices.SendAsync(_services, request);

    private static CreateStaffRequest NewStaff(string? name = null)
    {
        var tag = Guid.NewGuid().ToString("N")[..10];
        return new CreateStaffRequest
        {
            FullName = name ?? $"Staff {tag}",
            Username = $"staff.{tag}",
            Email = $"staff.{tag}@example.com",
            Password = "Str0ngPassword",
            ConfirmPassword = "Str0ngPassword",
        };
    }

    [Fact]
    public async Task Created_staff_can_sign_in_with_the_staff_role()
    {
        var request = NewStaff();

        var created = await Send(new CreateStaffCommand(request));

        created.Succeeded.Should().BeTrue(string.Join(" ", created.Errors));
        var login = await TestServices.WithIdentityAsync(_services, i => i.LoginAsync(request.Username, request.Password, default));
        login.Value!.Roles.Should().Equal(Roles.Staff);
    }

    [Fact]
    public async Task Staff_list_searches_name_username_and_email_and_hides_inactive()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var a = (await Send(new CreateStaffCommand(NewStaff($"Rosa {tag}")))).Value!;
        var b = (await Send(new CreateStaffCommand(NewStaff($"Ben {tag}")))).Value!;
        await Send(new SetStaffActiveCommand(b.Id, false));

        (await Send(new ListStaffQuery(tag.ToUpperInvariant(), false, 1, 10))).Items.Select(s => s.Id).Should().Equal(a.Id);
        (await Send(new ListStaffQuery(tag, true, 1, 10))).Items.Select(s => s.FullName).Should().Equal($"Ben {tag}", $"Rosa {tag}");
        (await Send(new ListStaffQuery(a.Username, true, 1, 10))).Items.Should().ContainSingle(s => s.Id == a.Id);
        (await Send(new ListStaffQuery("%", true, 1, 100))).Items.Should().NotContain(s => !s.FullName.Contains('%'),
            "'%' is matched literally, not as a wildcard");
    }

    [Fact]
    public async Task Deactivated_staff_cannot_sign_in_until_reactivated()
    {
        var request = NewStaff();
        var staff = (await Send(new CreateStaffCommand(request))).Value!;

        (await Send(new SetStaffActiveCommand(staff.Id, false))).IsActive.Should().BeFalse();
        (await TestServices.WithIdentityAsync(_services, i => i.LoginAsync(request.Username, request.Password, default)))
            .Errors.Should().ContainSingle().Which.Should().Contain("deactivated");

        (await Send(new SetStaffActiveCommand(staff.Id, true))).IsActive.Should().BeTrue();
        (await TestServices.WithIdentityAsync(_services, i => i.LoginAsync(request.Username, request.Password, default)))
            .Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Staff_can_be_renamed_and_given_a_new_email()
    {
        var staff = (await Send(new CreateStaffCommand(NewStaff()))).Value!;
        var email = $"new.{Guid.NewGuid():N}@example.com";

        var updated = await Send(new UpdateStaffCommand(staff.Id, new UpdateStaffRequest { FullName = "Rosa Updated", Email = email }));

        updated.Value.Should().BeEquivalentTo(new { FullName = "Rosa Updated", Email = email, staff.Username, IsActive = true });
    }

    [Fact]
    public async Task Staff_endpoints_cannot_touch_accounts_outside_the_staff_role()
    {
        var patient = new RegisterPatientRequest
        {
            FullName = "Not Staff",
            Username = $"p.{Guid.NewGuid():N}"[..20],
            Email = $"p.{Guid.NewGuid():N}@example.com",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Password = "Str0ngPassword",
            ConfirmPassword = "Str0ngPassword",
        };
        var patientId = (await TestServices.WithIdentityAsync(_services, i => i.RegisterPatientAsync(patient, default))).Value;

        await FluentActions.Awaiting(() => Send(new SetStaffActiveCommand(patientId, false))).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => Send(new UpdateStaffCommand(patientId, new UpdateStaffRequest { FullName = "X", Email = "x@example.com" })))
            .Should().ThrowAsync<NotFoundException>();
        (await TestServices.WithIdentityAsync(_services, i => i.LoginAsync(patient.Username, patient.Password, default)))
            .Succeeded.Should().BeTrue("the patient account must be untouched");
    }
}
