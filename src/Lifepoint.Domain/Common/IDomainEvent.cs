namespace Lifepoint.Domain.Common;

public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
