using FluentValidation;
using Lifepoint.Shared.Booking;

namespace Lifepoint.Shared.Clinical;

public sealed record SoapNoteDto(string Subjective, string Objective, string Assessment, string Plan);

public sealed record PrescriptionItemDto(string Drug, string Dosage, string Frequency, string Duration, string? Instructions);

public sealed record PrescriptionDto(Guid Id, DateTimeOffset IssuedAt, IReadOnlyList<PrescriptionItemDto> Items);

/// <summary>What the doctor needs about the patient during a visit.</summary>
public sealed record PatientChartDto(Guid Id, string FullName, DateOnly DateOfBirth, string? PhoneNumber, string? MedicalHistory);

/// <summary>An earlier completed visit, newest first, so the doctor sees the patient's story.</summary>
public sealed record PastVisitDto(Guid AppointmentId, DateTimeOffset StartsAt, string DoctorName, string SpecialtyName, string? Assessment, string? Plan);

public sealed record ConsultationDto(
    AppointmentDto Appointment,
    PatientChartDto Patient,
    SoapNoteDto? Note,
    PrescriptionDto? Prescription,
    IReadOnlyList<PastVisitDto> History);

/// <summary>What a patient sees after a completed visit: the plan and any prescription.</summary>
public sealed record VisitSummaryDto(AppointmentDto Appointment, string? Plan, PrescriptionDto? Prescription);

public sealed class SaveSoapNoteRequest
{
    public string Subjective { get; set; } = "";
    public string Objective { get; set; } = "";
    public string Assessment { get; set; } = "";
    public string Plan { get; set; } = "";
}

public sealed class PrescriptionItemInput
{
    public string Drug { get; set; } = "";
    public string Dosage { get; set; } = "";
    public string Frequency { get; set; } = "";
    public string Duration { get; set; } = "";
    public string? Instructions { get; set; }
}

/// <summary>Replaces the visit's prescription. An empty list removes it.</summary>
public sealed class SavePrescriptionRequest
{
    public List<PrescriptionItemInput> Items { get; set; } = [];
}

public static class ClinicalLimits
{
    public const int NoteSectionMaxLength = 4000;
    public const int MaxPrescriptionItems = 20;
}

public sealed class SaveSoapNoteRequestValidator : AbstractValidator<SaveSoapNoteRequest>
{
    public SaveSoapNoteRequestValidator()
    {
        RuleFor(x => x.Subjective).MaximumLength(ClinicalLimits.NoteSectionMaxLength);
        RuleFor(x => x.Objective).MaximumLength(ClinicalLimits.NoteSectionMaxLength);
        RuleFor(x => x.Assessment).MaximumLength(ClinicalLimits.NoteSectionMaxLength);
        RuleFor(x => x.Plan).MaximumLength(ClinicalLimits.NoteSectionMaxLength);
    }
}

public sealed class PrescriptionItemInputValidator : AbstractValidator<PrescriptionItemInput>
{
    public PrescriptionItemInputValidator()
    {
        RuleFor(x => x.Drug).NotEmpty().WithMessage("Enter the medicine.").MaximumLength(200);
        RuleFor(x => x.Dosage).NotEmpty().WithMessage("Enter the dosage.").MaximumLength(100);
        RuleFor(x => x.Frequency).NotEmpty().WithMessage("Enter how often.").MaximumLength(100);
        RuleFor(x => x.Duration).NotEmpty().WithMessage("Enter for how long.").MaximumLength(100);
        RuleFor(x => x.Instructions).MaximumLength(500);
    }
}

public sealed class SavePrescriptionRequestValidator : AbstractValidator<SavePrescriptionRequest>
{
    public SavePrescriptionRequestValidator()
    {
        RuleFor(x => x.Items).NotNull()
            .Must(i => i is null || i.Count <= ClinicalLimits.MaxPrescriptionItems)
            .WithMessage($"A prescription can have at most {ClinicalLimits.MaxPrescriptionItems} medicines.");
        RuleForEach(x => x.Items).SetValidator(new PrescriptionItemInputValidator());
    }
}
