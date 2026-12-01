using FluentAssertions;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.ValueObjects;

namespace Lifepoint.UnitTests.Domain;

public class TimeSlotTests
{
    private static readonly DateTimeOffset T0 = new(2027, 1, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Rejects_slot_that_ends_before_or_when_it_starts()
    {
        FluentActions.Invoking(() => new TimeSlot(T0, T0)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => new TimeSlot(T0, T0.AddMinutes(-1))).Should().Throw<DomainException>();
    }

    [Fact]
    public void Normalises_to_utc()
    {
        var local = new DateTimeOffset(2027, 1, 4, 17, 0, 0, TimeSpan.FromHours(8));
        new TimeSlot(local, local.AddMinutes(30)).Start.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Back_to_back_slots_do_not_overlap_because_intervals_are_half_open()
    {
        var first = new TimeSlot(T0, T0.AddMinutes(30));
        var next = new TimeSlot(T0.AddMinutes(30), T0.AddMinutes(60));
        first.Overlaps(next).Should().BeFalse();
    }

    [Fact]
    public void Partially_covering_slots_overlap()
    {
        var first = new TimeSlot(T0, T0.AddMinutes(30));
        var clash = new TimeSlot(T0.AddMinutes(15), T0.AddMinutes(45));
        first.Overlaps(clash).Should().BeTrue();
        clash.Overlaps(first).Should().BeTrue();
    }
}
