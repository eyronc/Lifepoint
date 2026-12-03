using FluentValidation;

namespace Lifepoint.Shared.Scheduling;

public sealed class WeeklyHoursItemValidator : AbstractValidator<WeeklyHoursItem>
{
    public WeeklyHoursItemValidator()
    {
        RuleFor(x => x.Day).IsInEnum();
        RuleFor(x => x.Start).NotNull().WithMessage("Enter a start time.");
        RuleFor(x => x.End).NotNull().WithMessage("Enter an end time.")
            .GreaterThan(x => x.Start).When(x => x.Start is not null, ApplyConditionTo.CurrentValidator).WithMessage("End must be after start.");
        RuleFor(x => x.SlotMinutes).InclusiveBetween(5, 240).WithMessage("Slots must be 5 to 240 minutes.");
        RuleFor(x => x).Must(x => (x.End!.Value - x.Start!.Value).TotalMinutes >= x.SlotMinutes)
            .When(x => x.Start is not null && x.End is not null && x.End > x.Start)
            .WithName("SlotMinutes").WithMessage("The hours are shorter than one slot.");
    }
}

public sealed class SaveWeeklyHoursRequestValidator : AbstractValidator<SaveWeeklyHoursRequest>
{
    public SaveWeeklyHoursRequestValidator()
    {
        RuleFor(x => x.Hours).NotNull();
        RuleForEach(x => x.Hours).SetValidator(new WeeklyHoursItemValidator());
        RuleFor(x => x.Hours).Must(NotOverlap).WithMessage("Two rows overlap on the same day.");
    }

    private static bool NotOverlap(List<WeeklyHoursItem>? hours) =>
        hours is null || !hours
            .Where(h => h.Start is not null && h.End is not null)
            .GroupBy(h => h.Day)
            .Any(day => day.OrderBy(h => h.Start).Zip(day.OrderBy(h => h.Start).Skip(1)).Any(p => p.Second.Start < p.First.End));
}

public sealed class AddLeaveRequestValidator : AbstractValidator<AddLeaveRequest>
{
    public AddLeaveRequestValidator()
    {
        RuleFor(x => x.From).NotNull().WithMessage("Choose the first day of leave.");
        RuleFor(x => x.To).NotNull().WithMessage("Choose the last day of leave.")
            .GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null, ApplyConditionTo.CurrentValidator).WithMessage("The last day can't be before the first.");
        RuleFor(x => x).Must(x => x.To!.Value.DayNumber - x.From!.Value.DayNumber < SchedulingLimits.MaxLeaveDays)
            .When(x => x.From is not null && x.To is not null)
            .WithName("To").WithMessage($"Leave can't be longer than {SchedulingLimits.MaxLeaveDays} days.");
        RuleFor(x => x.Reason).MaximumLength(250);
    }
}
