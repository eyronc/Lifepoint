using FluentAssertions;
using Lifepoint.Application.Scheduling;
using Lifepoint.Domain.ValueObjects;
using Lifepoint.Shared.Scheduling;

namespace Lifepoint.UnitTests.Scheduling;

public class SlotCalculatorTests
{
    private static readonly ClinicTime Manila = new("Asia/Manila"); // UTC+8, no daylight saving
    private static readonly DateOnly Monday = new(2027, 3, 1);
    private static readonly DateTimeOffset LongBefore = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static WeeklyHoursDto Hours(DayOfWeek day, int startHour, int endHour, int slot = 30) =>
        new(day, new TimeOnly(startHour, 0), new TimeOnly(endHour, 0), slot);

    private static DateTimeOffset At(DateOnly date, int hour, int minute = 0) => Manila.ToInstant(date, new TimeOnly(hour, minute));

    private static int LocalMinutes(SlotDto s) => Manila.ToLocal(s.StartsAt).Hour * 60 + Manila.ToLocal(s.StartsAt).Minute;

    [Fact]
    public void Splits_working_hours_into_slots_in_clinic_time()
    {
        var days = SlotCalculator.OpenSlots([Hours(DayOfWeek.Monday, 9, 11)], [], Monday, 1, Manila, LongBefore);

        days.Should().ContainSingle();
        days[0].Slots.Select(LocalMinutes).Should().Equal(540, 570, 600, 630);
        days[0].Slots[0].StartsAt.Should().Be(new DateTimeOffset(2027, 3, 1, 1, 0, 0, TimeSpan.Zero), "09:00 in Manila is 01:00 UTC");
    }

    [Fact]
    public void A_partial_slot_at_the_end_of_the_day_is_not_offered()
    {
        var days = SlotCalculator.OpenSlots([Hours(DayOfWeek.Monday, 9, 10, slot: 40)], [], Monday, 1, Manila, LongBefore);

        days[0].Slots.Should().ContainSingle();
    }

    [Fact]
    public void Days_without_hours_are_returned_empty()
    {
        var days = SlotCalculator.OpenSlots([Hours(DayOfWeek.Monday, 9, 10)], [], Monday, 7, Manila, LongBefore);

        days.Select(d => d.Date).Should().Equal(Enumerable.Range(0, 7).Select(i => Monday.AddDays(i)));
        days.Skip(1).Should().OnlyContain(d => d.Slots.Count == 0);
    }

    [Fact]
    public void Past_slots_are_removed()
    {
        var days = SlotCalculator.OpenSlots([Hours(DayOfWeek.Monday, 9, 11)], [], Monday, 1, Manila, At(Monday, 9, 45));

        days[0].Slots.Select(LocalMinutes).Should().Equal(600, 630);
    }

    [Fact]
    public void Booked_visits_and_leave_block_every_slot_they_touch()
    {
        var booked = new TimeSlot(At(Monday, 9, 15), At(Monday, 9, 45)); // touches 9:00 and 9:30
        var leave = new TimeSlot(At(Monday, 10, 30), At(Monday, 12, 0));

        var days = SlotCalculator.OpenSlots([Hours(DayOfWeek.Monday, 9, 11)], [booked, leave], Monday, 1, Manila, LongBefore);

        days[0].Slots.Should().ContainSingle().Which.StartsAt.Should().Be(At(Monday, 10));
    }

    [Fact]
    public void A_visit_ending_exactly_at_a_slot_start_does_not_block_it()
    {
        var booked = new TimeSlot(At(Monday, 8, 30), At(Monday, 9));

        var days = SlotCalculator.OpenSlots([Hours(DayOfWeek.Monday, 9, 10)], [booked], Monday, 1, Manila, LongBefore);

        days[0].Slots.Should().HaveCount(2);
    }

    [Fact]
    public void Split_shifts_on_one_day_are_both_offered_in_order()
    {
        var days = SlotCalculator.OpenSlots(
            [Hours(DayOfWeek.Monday, 14, 15, 60), Hours(DayOfWeek.Monday, 8, 9, 60)], [], Monday, 1, Manila, LongBefore);

        days[0].Slots.Select(LocalMinutes).Should().Equal(480, 840);
    }

    [Fact]
    public void Daylight_saving_days_keep_wall_clock_hours()
    {
        var newYork = new ClinicTime("America/New_York");
        var springForward = new DateOnly(2027, 3, 14); // a Sunday: clocks jump 02:00 -> 03:00

        var days = SlotCalculator.OpenSlots([Hours(DayOfWeek.Sunday, 9, 10, 60)], [], springForward, 1, newYork, LongBefore);

        newYork.ToLocal(days[0].Slots.Single().StartsAt).Hour.Should().Be(9);
        days[0].Slots.Single().StartsAt.Offset.Should().Be(TimeSpan.Zero, "instants are always UTC");
    }
}
