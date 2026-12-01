namespace Lifepoint.Application.Abstractions;

public interface ICurrentUser
{
    Guid? UserId { get; }
}
