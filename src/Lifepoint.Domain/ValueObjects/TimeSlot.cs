using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.ValueObjects;

/// <summary>A half-open UTC interval [Start, End).</summary>
public sealed record TimeSlot
{
    public DateTimeOffset Start { get; }
    public DateTimeOffset End { get; }

    public TimeSlot(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
            throw new DomainException("A time slot must end after it starts.");

        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
    }

    public TimeSpan Duration => End - Start;

    public bool Overlaps(TimeSlot other) => Start < other.End && other.Start < End;
}
