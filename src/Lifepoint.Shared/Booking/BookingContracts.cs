using FluentValidation;

namespace Lifepoint.Shared.Booking;

/// <summary>Mirrors Lifepoint.Domain.Enums.AppointmentType (same names).</summary>
public enum VisitType
{
    InClinic,
    Telemedicine,
}

/// <summary>Mirrors Lifepoint.Domain.Enums.AppointmentStatus (same names).</summary>
public enum VisitStatus
{
    Scheduled,
    CheckedIn,
    InProgress,
    Completed,
    Cancelled,
    NoShow,
}

public sealed record SpecialtyOption(Guid Id, string Name, int DoctorCount);

public sealed record DoctorOption(Guid Id, string FullName, Guid SpecialtyId, string SpecialtyName);

/// <summary>One visit, as patients, doctors and the front desk see it.</summary>
public sealed record AppointmentDto(
    Guid Id,
    Guid DoctorId,
    string DoctorName,
    string SpecialtyName,
    Guid PatientId,
    string PatientName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    VisitType Type,
    VisitStatus Status,
    string? Reason,
    bool HasPrescription,
    bool PatientReady);

public enum AppointmentScope
{
    Upcoming,
    Past,
}

/// <summary>Book one open slot. Mutable so it can bind to a Blazor form.</summary>
public sealed class BookAppointmentRequest
{
    public Guid? DoctorId { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public VisitType Type { get; set; } = VisitType.InClinic;
    public string? Reason { get; set; }
}

public sealed record PatientProfileDto(
    Guid Id,
    string FullName,
    DateOnly DateOfBirth,
    string? PhoneNumber,
    string? MedicalHistory,
    string? Email,
    string? Username);

public sealed class UpdatePatientProfileRequest
{
    public string FullName { get; set; } = "";
    public DateOnly? DateOfBirth { get; set; }
    public string? PhoneNumber { get; set; }
    public string? MedicalHistory { get; set; }
}

public static class BookingLimits
{
    public const int ReasonMaxLength = 500;
    public const int MedicalHistoryMaxLength = 4000;
    public const int BookingWindowDays = 60;
}

public sealed class BookAppointmentRequestValidator : AbstractValidator<BookAppointmentRequest>
{
    public BookAppointmentRequestValidator()
    {
        RuleFor(x => x.DoctorId).NotNull().WithMessage("Choose a doctor.").NotEqual(Guid.Empty).WithMessage("Choose a doctor.");
        RuleFor(x => x.StartsAt).NotNull().WithMessage("Choose a time.");
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(BookingLimits.ReasonMaxLength);
    }
}

public sealed class UpdatePatientProfileRequestValidator : AbstractValidator<UpdatePatientProfileRequest>
{
    public UpdatePatientProfileRequestValidator(TimeProvider? clock = null)
    {
        var today = DateOnly.FromDateTime((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the full name.").MaximumLength(150);
        RuleFor(x => x.DateOfBirth)
            .NotNull().WithMessage("Enter the date of birth.")
            .LessThanOrEqualTo(today).WithMessage("Date of birth cannot be in the future.")
            .GreaterThan(today.AddYears(-130)).WithMessage("Enter a valid date of birth.");
        RuleFor(x => x.PhoneNumber).MaximumLength(32)
            .Matches(@"^[0-9+()\-\s]*$").WithMessage("Phone numbers may only contain digits, spaces, +, - and brackets.");
        RuleFor(x => x.MedicalHistory).MaximumLength(BookingLimits.MedicalHistoryMaxLength);
    }
}

/// <summary>Video visit rules the UI needs (mirrors Appointment.WaitingRoomOpensBefore in the domain).</summary>
public static class VideoVisits
{
    public static readonly TimeSpan WaitingRoomOpensBefore = TimeSpan.FromMinutes(15);

    /// <summary>
    /// True while the patient may enter the online waiting room, or rejoin it once there (a running-late doctor can
    /// still be on the call after the slot ends).
    /// </summary>
    public static bool CanJoin(AppointmentDto a, DateTimeOffset now) =>
        a.Type == VisitType.Telemedicine && a.Status switch
        {
            VisitStatus.Scheduled => now >= a.StartsAt - WaitingRoomOpensBefore && now < a.EndsAt,
            VisitStatus.CheckedIn or VisitStatus.InProgress => true,
            _ => false,
        };
}
