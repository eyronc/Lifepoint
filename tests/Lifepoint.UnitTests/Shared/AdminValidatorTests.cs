using FluentAssertions;
using Lifepoint.Shared.Admin;

namespace Lifepoint.UnitTests.Shared;

public class AdminValidatorTests
{
    private static CreateDoctorRequest ValidCreate() => new()
    {
        FullName = "Dr. Ana Reyes",
        Username = "ana.reyes",
        Email = "ana@example.com",
        SpecialtyId = Guid.NewGuid(),
        LicenseNumber = "PRC-0012345",
        Password = "Str0ngPassword",
        ConfirmPassword = "Str0ngPassword",
    };

    [Fact]
    public void Valid_create_request_passes() =>
        new CreateDoctorRequestValidator().Validate(ValidCreate()).IsValid.Should().BeTrue();

    [Fact]
    public void Create_request_reports_each_broken_rule()
    {
        var request = ValidCreate();
        request.FullName = "";
        request.Username = "a b";
        request.Email = "not-an-email";
        request.SpecialtyId = null;
        request.LicenseNumber = "";
        request.Password = "weak";
        request.ConfirmPassword = "different";

        var result = new CreateDoctorRequestValidator().Validate(request);

        result.Errors.Select(e => e.PropertyName).Distinct().Should().BeEquivalentTo(
            "FullName", "Username", "Email", "SpecialtyId", "LicenseNumber", "Password", "ConfirmPassword");
    }

    [Fact]
    public void Empty_guid_specialty_is_rejected()
    {
        var request = ValidCreate();
        request.SpecialtyId = Guid.Empty;

        new CreateDoctorRequestValidator().Validate(request).Errors
            .Should().ContainSingle(e => e.PropertyName == "SpecialtyId" && e.ErrorMessage == "Choose a specialty.");
    }

    [Fact]
    public void Update_request_needs_name_email_specialty_and_license()
    {
        var result = new UpdateDoctorRequestValidator().Validate(new UpdateDoctorRequest());

        result.Errors.Select(e => e.PropertyName).Distinct()
            .Should().BeEquivalentTo("FullName", "Email", "SpecialtyId", "LicenseNumber");
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("Cardiology", true)]
    public void Specialty_name_is_required(string name, bool valid) =>
        new SaveSpecialtyRequestValidator().Validate(new SaveSpecialtyRequest { Name = name }).IsValid.Should().Be(valid);

    [Fact]
    public void Specialty_name_is_limited_to_100_characters() =>
        new SaveSpecialtyRequestValidator().Validate(new SaveSpecialtyRequest { Name = new string('x', 101) })
            .IsValid.Should().BeFalse();

    [Fact]
    public void Staff_create_request_uses_the_shared_password_and_username_rules()
    {
        var request = new CreateStaffRequest
        {
            FullName = "Rosa Cruz",
            Username = "rosa cruz",
            Email = "rosa@example.com",
            Password = "alllowercase1",
            ConfirmPassword = "alllowercase1",
        };

        var result = new CreateStaffRequestValidator().Validate(request);

        result.Errors.Select(e => e.ErrorMessage).Should().BeEquivalentTo(
            "Username may only contain letters, digits, '.', '_' and '-'.",
            "Password needs an uppercase letter.");
    }

    [Fact]
    public void Staff_update_request_needs_name_and_valid_email()
    {
        var result = new UpdateStaffRequestValidator().Validate(new UpdateStaffRequest { Email = "nope" });

        result.Errors.Select(e => e.PropertyName).Distinct().Should().BeEquivalentTo("FullName", "Email");
    }
}
