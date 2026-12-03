using FluentValidation;

namespace Lifepoint.Shared.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().WithMessage("Enter your username.").MaximumLength(64);
        RuleFor(x => x.Password).NotEmpty().WithMessage("Enter your password.").MaximumLength(128);
    }
}

public sealed class RegisterPatientRequestValidator : AbstractValidator<RegisterPatientRequest>
{
    public const int MinPasswordLength = PasswordRules.MinLength;

    public RegisterPatientRequestValidator(TimeProvider? clock = null)
    {
        var today = DateOnly.FromDateTime((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime);

        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Username).LifepointUsername();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.DateOfBirth)
            .NotNull().WithMessage("Enter your date of birth.")
            .LessThanOrEqualTo(today).WithMessage("Date of birth cannot be in the future.")
            .GreaterThan(today.AddYears(-130)).WithMessage("Enter a valid date of birth.");
        RuleFor(x => x.Password).LifepointPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Passwords do not match.");
    }
}

/// <summary>The one password policy, matching the Identity options in Lifepoint.Infrastructure.</summary>
public static class PasswordRules
{
    public const int MinLength = 10;

    public static IRuleBuilderOptions<T, string> LifepointPassword<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty()
        .MinimumLength(MinLength)
        .Matches("[A-Z]").WithMessage("Password needs an uppercase letter.")
        .Matches("[a-z]").WithMessage("Password needs a lowercase letter.")
        .Matches("[0-9]").WithMessage("Password needs a digit.");
}

/// <summary>Usernames for every kind of account.</summary>
public static class UsernameRules
{
    public static IRuleBuilderOptions<T, string> LifepointUsername<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty()
        .Length(3, 64)
        .Matches("^[a-zA-Z0-9._-]+$").WithMessage("Username may only contain letters, digits, '.', '_' and '-'.");
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Enter the email address on your account.")
            .EmailAddress().WithMessage("Enter a valid email address.")
            .MaximumLength(256);
    }
}
