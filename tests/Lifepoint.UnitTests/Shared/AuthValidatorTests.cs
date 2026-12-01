using FluentAssertions;
using Lifepoint.Shared.Auth;
using Microsoft.Extensions.Time.Testing;

namespace Lifepoint.UnitTests.Shared;

public class AuthValidatorTests
{
    [Fact]
    public void Login_requires_username_and_password()
    {
        var result = new LoginRequestValidator().Validate(new LoginRequest());
        result.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo(["Username", "Password"]);
    }

    [Fact]
    public void Login_accepts_filled_form()
    {
        new LoginRequestValidator().Validate(new LoginRequest { Username = "jdoe", Password = "x" })
            .IsValid.Should().BeTrue();
    }

    private static readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

    private static RegisterPatientRequest ValidRegistration() => new()
    {
        FullName = "Juan Dela Cruz",
        Username = "juan.dc",
        Email = "juan@example.com",
        DateOfBirth = new DateOnly(1990, 5, 17),
        Password = "Str0ngPassword",
        ConfirmPassword = "Str0ngPassword",
    };

    [Fact]
    public void Register_accepts_valid_request()
    {
        new RegisterPatientRequestValidator(Clock).Validate(ValidRegistration()).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("short1A")]
    [InlineData("alllowercase1")]
    [InlineData("ALLUPPERCASE1")]
    [InlineData("NoDigitsHere")]
    public void Register_rejects_weak_passwords(string password)
    {
        var request = ValidRegistration();
        request.Password = request.ConfirmPassword = password;
        new RegisterPatientRequestValidator(Clock).Validate(request).Errors
            .Should().Contain(e => e.PropertyName == "Password");
    }

    [Fact]
    public void Register_rejects_mismatched_confirmation_future_birthdate_and_bad_username()
    {
        var request = ValidRegistration();
        request.ConfirmPassword = "Different1Password";
        request.DateOfBirth = new DateOnly(2026, 12, 2);
        request.Username = "has space";

        new RegisterPatientRequestValidator(Clock).Validate(request).Errors.Select(e => e.PropertyName)
            .Should().Contain(["ConfirmPassword", "DateOfBirth", "Username"]);
    }

    [Theory]
    [InlineData("", "Enter the email address on your account.")]
    [InlineData("not-an-email", "Enter a valid email address.")]
    public void Forgot_password_rejects_missing_or_malformed_email(string email, string message) =>
        new ForgotPasswordRequestValidator().Validate(new ForgotPasswordRequest { Email = email })
            .Errors.Select(e => e.ErrorMessage).Should().Contain(message);

    [Fact]
    public void Forgot_password_accepts_a_valid_email() =>
        new ForgotPasswordRequestValidator().Validate(new ForgotPasswordRequest { Email = "p1@example.com" })
            .IsValid.Should().BeTrue();
}
