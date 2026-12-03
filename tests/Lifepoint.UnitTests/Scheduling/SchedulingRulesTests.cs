using FluentAssertions;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Shared.Scheduling;
using Lifepoint.Web.Services;

namespace Lifepoint.UnitTests.Scheduling;

public class SchedulingRulesTests
{
    private static WeeklyHoursItem Row(DayOfWeek day, int start, int end, int slot = 30) =>
        new() { Day = day, Start = new TimeOnly(start, 0), End = new TimeOnly(end, 0), SlotMinutes = slot };

    [Fact]
    public void Weekly_hours_reject_overlapping_rows_on_the_same_day()
    {
        var request = new SaveWeeklyHoursRequest { Hours = [Row(DayOfWeek.Monday, 9, 12), Row(DayOfWeek.Monday, 11, 14), Row(DayOfWeek.Tuesday, 9, 12)] };

        new SaveWeeklyHoursRequestValidator().Validate(request).Errors
            .Should().ContainSingle(e => e.ErrorMessage == "Two rows overlap on the same day.");
    }

    [Fact]
    public void Weekly_hours_accept_back_to_back_rows_and_an_empty_week()
    {
        new SaveWeeklyHoursRequestValidator().Validate(new SaveWeeklyHoursRequest { Hours = [Row(DayOfWeek.Monday, 9, 12), Row(DayOfWeek.Monday, 12, 14)] })
            .IsValid.Should().BeTrue();
        new SaveWeeklyHoursRequestValidator().Validate(new SaveWeeklyHoursRequest()).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(12, 9, 30, "End must be after start.")]
    [InlineData(9, 10, 90, "The hours are shorter than one slot.")]
    [InlineData(9, 17, 2, "Slots must be 5 to 240 minutes.")]
    public void Weekly_hours_row_rules(int start, int end, int slot, string message) =>
        new WeeklyHoursItemValidator().Validate(Row(DayOfWeek.Monday, start, end, slot)).Errors
            .Should().ContainSingle(e => e.ErrorMessage == message);

    [Fact]
    public void Weekly_hours_row_needs_both_times_even_when_both_are_missing() =>
        new WeeklyHoursItemValidator().Validate(new WeeklyHoursItem { Start = null, End = null }).Errors.Select(e => e.PropertyName)
            .Should().BeEquivalentTo("Start", "End");

    [Fact]
    public void Leave_needs_both_days_in_order()
    {
        new AddLeaveRequestValidator().Validate(new AddLeaveRequest()).Errors.Select(e => e.PropertyName)
            .Should().BeEquivalentTo("From", "To");
        new AddLeaveRequestValidator().Validate(new AddLeaveRequest { From = new(2027, 3, 5), To = new(2027, 3, 4) })
            .Errors.Should().ContainSingle(e => e.ErrorMessage == "The last day can't be before the first.");
        new AddLeaveRequestValidator().Validate(new AddLeaveRequest { From = new(2027, 3, 5), To = new(2027, 3, 5) })
            .IsValid.Should().BeTrue("a single day is valid");
    }

    [Fact]
    public void Replacing_the_week_is_all_or_nothing()
    {
        var doctor = new DoctorProfile(Guid.NewGuid(), "Dr. Reyes", Guid.NewGuid(), "PRC-1");
        doctor.ReplaceWeeklySchedule([(DayOfWeek.Monday, new(9, 0), new(12, 0), 30)]);

        var act = () => doctor.ReplaceWeeklySchedule([
            (DayOfWeek.Tuesday, new(9, 0), new(12, 0), 30),
            (DayOfWeek.Tuesday, new(11, 0), new(13, 0), 30),
        ]);

        act.Should().Throw<DomainException>();
        doctor.Schedule.Should().ContainSingle().Which.Day.Should().Be(DayOfWeek.Monday);
    }

    [Fact]
    public void Removing_unknown_leave_is_rejected()
    {
        var doctor = new DoctorProfile(Guid.NewGuid(), "Dr. Reyes", Guid.NewGuid(), "PRC-1");
        var leave = doctor.AddLeave(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1), null);

        doctor.Invoking(d => d.RemoveLeave(Guid.NewGuid())).Should().Throw<DomainException>();
        doctor.RemoveLeave(leave.Id);
        doctor.Leave.Should().BeEmpty();
    }

    [Fact]
    public void Clinic_day_boundaries_and_leave_labels_use_clinic_time()
    {
        var manila = new ClinicTime("Asia/Manila");
        var day = new DateOnly(2027, 3, 1);

        manila.StartOfDay(day).Should().Be(new DateTimeOffset(2027, 2, 28, 16, 0, 0, TimeSpan.Zero));
        manila.Today(new DateTimeOffset(2027, 2, 28, 16, 30, 0, TimeSpan.Zero)).Should().Be(day, "00:30 in Manila is already March 1");

        var oneDay = new LeaveDto(Guid.NewGuid(), manila.StartOfDay(day), manila.StartOfDay(day.AddDays(1)), null);
        var threeDays = new LeaveDto(Guid.NewGuid(), manila.StartOfDay(day), manila.StartOfDay(day.AddDays(3)), null);
        manila.LeaveDays(oneDay).Should().Be("Mon, Mar 1");
        manila.LeaveDays(threeDays).Should().Be("Mon, Mar 1 – Wed, Mar 3");
    }
}
