namespace Shared.Events;

public interface IEvent
{
    Guid EventId { get; }
    DateTime OccurredAt { get; }
}
