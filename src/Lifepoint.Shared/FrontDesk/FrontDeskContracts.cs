using FluentValidation;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Scheduling;

namespace Lifepoint.Shared.FrontDesk;

/// <summary>One clinic day across every active doctor: who is booked, what is still open, who is away.</summary>
public sealed record DayCalendarDto(DateOnly Date, IReadOnlyList<DoctorDayDto> Doctors);

public sealed record DoctorDayDto(
    Guid DoctorId,
    string DoctorName,
    string SpecialtyName,
    bool OnLeave,
    IReadOnlyList<AppointmentDto> Appointments,
    IReadOnlyList<SlotDto> OpenSlots);

public sealed record PatientSummaryDto(
    Guid Id,
    string FullName,
    DateOnly DateOfBirth,
    string? PhoneNumber,
    bool HasOnlineAccount,
    string? Username);

/// <summary>Everything the front desk sees about one patient, including their visits (newest first).</summary>
public sealed record PatientRecordDto(
    PatientSummaryDto Patient,
    string? Email,
    string? MedicalHistory,
    IReadOnlyList<AppointmentDto> Visits);

/// <summary>Registers a walk-in who has no online account, or edits any patient's details.</summary>
public sealed class SavePatientRequest
{
    public string FullName { get; set; } = "";
    public DateOnly? DateOfBirth { get; set; }
    public string? PhoneNumber { get; set; }
    public string? MedicalHistory { get; set; }
}

/// <summary>Books an open slot for a patient, at the desk or on the phone.</summary>
public sealed class DeskBookingRequest
{
    public Guid? PatientId { get; set; }
    public Guid? DoctorId { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public VisitType Type { get; set; } = VisitType.InClinic;
    public string? Reason { get; set; }
}

/// <summary>
/// An urgent walk-in: take the earliest open slot today, with this doctor or (no doctor given) with any doctor
/// of the specialty, or any doctor at all. The patient is checked in straight away.
/// </summary>
public sealed class UrgentWalkInRequest
{
    public Guid? PatientId { get; set; }
    public Guid? DoctorId { get; set; }
    public Guid? SpecialtyId { get; set; }
    public string? Reason { get; set; }
}

public sealed class SavePatientRequestValidator : AbstractValidator<SavePatientRequest>
{
    public SavePatientRequestValidator(TimeProvider? clock = null)
    {
        var today = DateOnly.FromDateTime((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the patient's full name.").MaximumLength(150);
        RuleFor(x => x.DateOfBirth)
            .NotNull().WithMessage("Enter the date of birth.")
            .LessThanOrEqualTo(today).WithMessage("Date of birth cannot be in the future.")
            .GreaterThan(today.AddYears(-130)).WithMessage("Enter a valid date of birth.");
        RuleFor(x => x.PhoneNumber).MaximumLength(32)
            .Matches(@"^[0-9+()\-\s]*$").WithMessage("Phone numbers may only contain digits, spaces, +, - and brackets.");
        RuleFor(x => x.MedicalHistory).MaximumLength(BookingLimits.MedicalHistoryMaxLength);
    }
}

public sealed class DeskBookingRequestValidator : AbstractValidator<DeskBookingRequest>
{
    public DeskBookingRequestValidator()
    {
        RuleFor(x => x.PatientId).NotNull().WithMessage("Choose a patient.").NotEqual(Guid.Empty).WithMessage("Choose a patient.");
        RuleFor(x => x.DoctorId).NotNull().WithMessage("Choose a doctor.").NotEqual(Guid.Empty).WithMessage("Choose a doctor.");
        RuleFor(x => x.StartsAt).NotNull().WithMessage("Choose a time.");
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(BookingLimits.ReasonMaxLength);
    }
}

public sealed class UrgentWalkInRequestValidator : AbstractValidator<UrgentWalkInRequest>
{
    public UrgentWalkInRequestValidator()
    {
        RuleFor(x => x.PatientId).NotNull().WithMessage("Choose a patient.").NotEqual(Guid.Empty).WithMessage("Choose a patient.");
        RuleFor(x => x.Reason).MaximumLength(BookingLimits.ReasonMaxLength);
    }
}
