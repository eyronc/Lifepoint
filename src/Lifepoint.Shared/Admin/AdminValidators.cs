using FluentValidation;
using Lifepoint.Shared.Auth;

namespace Lifepoint.Shared.Admin;

public sealed class SaveSpecialtyRequestValidator : AbstractValidator<SaveSpecialtyRequest>
{
    public SaveSpecialtyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the specialty name.").MaximumLength(100);
    }
}

public sealed class CreateDoctorRequestValidator : AbstractValidator<CreateDoctorRequest>
{
    public CreateDoctorRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the doctor's full name.").MaximumLength(150);
        RuleFor(x => x.Username)
            .NotEmpty()
            .Length(3, 64)
            .Matches("^[a-zA-Z0-9._-]+$").WithMessage("Username may only contain letters, digits, '.', '_' and '-'.");
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.SpecialtyId).NotNull().WithMessage("Choose a specialty.").NotEqual(Guid.Empty).WithMessage("Choose a specialty.");
        RuleFor(x => x.LicenseNumber).NotEmpty().WithMessage("Enter the license number.").MaximumLength(50);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(RegisterPatientRequestValidator.MinPasswordLength)
            .Matches("[A-Z]").WithMessage("Password needs an uppercase letter.")
            .Matches("[a-z]").WithMessage("Password needs a lowercase letter.")
            .Matches("[0-9]").WithMessage("Password needs a digit.");
        RuleFor(x => x.ConfirmPassword).Equal(x => x.Password).WithMessage("Passwords do not match.");
    }
}

public sealed class UpdateDoctorRequestValidator : AbstractValidator<UpdateDoctorRequest>
{
    public UpdateDoctorRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the doctor's full name.").MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.SpecialtyId).NotNull().WithMessage("Choose a specialty.").NotEqual(Guid.Empty).WithMessage("Choose a specialty.");
        RuleFor(x => x.LicenseNumber).NotEmpty().WithMessage("Enter the license number.").MaximumLength(50);
    }
}
