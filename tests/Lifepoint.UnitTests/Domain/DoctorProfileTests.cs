using FluentAssertions;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;

namespace Lifepoint.UnitTests.Domain;

public class DoctorProfileTests
{
    private static DoctorProfile Doctor() => new(Guid.NewGuid(), "Dr. Reyes", Guid.NewGuid(), "PRC-0012345");

    [Fact]
    public void Rejects_overlapping_hours_on_the_same_day()
    {
        var doctor = Doctor();
        doctor.AddWeeklyRule(DayOfWeek.Monday, new(9, 0), new(12, 0), 30);

        doctor.Invoking(d => d.AddWeeklyRule(DayOfWeek.Monday, new(11, 0), new(14, 0), 30))
            .Should().Throw<DomainException>();
        doctor.Invoking(d => d.AddWeeklyRule(DayOfWeek.Monday, new(13, 0), new(17, 0), 30))
            .Should().NotThrow();
        doctor.Invoking(d => d.AddWeeklyRule(DayOfWeek.Tuesday, new(9, 0), new(12, 0), 30))
            .Should().NotThrow();
    }

    [Theory]
    [InlineData(9, 0, 9, 0, 30)]   // empty range
    [InlineData(9, 0, 9, 20, 30)]  // shorter than one slot
    [InlineData(9, 0, 17, 0, 2)]   // slot too short
    public void Rejects_invalid_rules(int sh, int sm, int eh, int em, int slot)
    {
        Doctor().Invoking(d => d.AddWeeklyRule(DayOfWeek.Friday, new(sh, sm), new(eh, em), slot))
            .Should().Throw<DomainException>();
    }
}
