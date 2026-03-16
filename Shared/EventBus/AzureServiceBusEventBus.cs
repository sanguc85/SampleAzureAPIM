using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using Shared.Events;
using System.Text.Json;

namespace Shared.EventBus;

public class AzureServiceBusEventBus : IEventBus, IAsyncDisposable
{
    private readonly ServiceBusClient _client;
    private readonly ServiceBusSender _sender;
    private readonly ILogger<AzureServiceBusEventBus> _logger;
    private readonly string _topicName;

    public AzureServiceBusEventBus(
        string connectionString,
        string topicName,
        ILogger<AzureServiceBusEventBus> logger)
    {
        _client = new ServiceBusClient(connectionString);
        _topicName = topicName;
        _sender = _client.CreateSender(topicName);
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(TEvent @event) where TEvent : IEvent
    {
        try
        {
            var eventType = typeof(TEvent).Name;
            var messageBody = JsonSerializer.Serialize(@event);
            
            var message = new ServiceBusMessage(messageBody)
            {
                ContentType = "application/json",
                Subject = eventType,
                MessageId = @event.EventId.ToString(),
                CorrelationId = @event.EventId.ToString()
            };

            // Add custom properties
            message.ApplicationProperties.Add("EventType", eventType);
            message.ApplicationProperties.Add("EventId", @event.EventId);
            if (@event is { } && @event.GetType().GetProperty("OccurredOn") is { } occurredOnProp)
            {
                var occurredOnValue = occurredOnProp.GetValue(@event);
                if (occurredOnValue != null)
                {
                    message.ApplicationProperties.Add("OccurredOn", occurredOnValue);
                }
            }

            await _sender.SendMessageAsync(message);
            
            _logger.LogInformation(
                "Published event {EventType} with ID {EventId} to Service Bus topic {TopicName}",
                eventType, @event.EventId, _topicName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Failed to publish event {EventType} with ID {EventId}",
                typeof(TEvent).Name, @event.EventId);
            throw;
        }
    }

    public void Subscribe<TEvent>(Func<TEvent, Task> handler) where TEvent : IEvent
    {
        // Subscription is handled by Azure Functions or ServiceBusProcessor
        // This method is not used when using Azure Service Bus with Azure Functions
        throw new NotSupportedException(
            "Subscription is handled by Azure Service Bus subscriptions and Azure Functions. " +
            "Configure subscriptions in Azure Portal or using infrastructure as code.");
    }

    public async ValueTask DisposeAsync()
    {
        await _sender.DisposeAsync();
        await _client.DisposeAsync();
    }
}
