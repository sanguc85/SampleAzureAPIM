using Shared.Events;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
namespace Shared.EventBus;

public class InMemoryEventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Delegate>> _handlers = new();
    private readonly ILogger<InMemoryEventBus> _logger;

    public InMemoryEventBus(ILogger<InMemoryEventBus> logger)
    {
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(TEvent @event) where TEvent : IEvent
    {
        var eventType = typeof(TEvent);
        _logger.LogInformation("Publishing event {EventType} with ID {EventId}", 
            eventType.Name, @event.EventId);

        if (_handlers.TryGetValue(eventType, out var handlers))
        {
            var tasks = handlers
                .Cast<Func<TEvent, Task>>()
                .Select(handler => handler(@event));

            await Task.WhenAll(tasks);
        }
        else
        {
            _logger.LogWarning("No handlers registered for event {EventType}", eventType.Name);
        }
    }

    public void Subscribe<TEvent>(Func<TEvent, Task> handler) where TEvent : IEvent
    {
        var eventType = typeof(TEvent);
        _handlers.AddOrUpdate(
            eventType,
            new List<Delegate> { handler },
            (key, existingHandlers) =>
            {
                existingHandlers.Add(handler);
                return existingHandlers;
            });

        _logger.LogInformation("Subscribed handler for event {EventType}", eventType.Name);
    }
}
