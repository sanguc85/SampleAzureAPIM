using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Orders.API.EventHandlers;
using Shared.Events;
using System.Text.Json;

namespace EventHandlers.Functions;

public class ProductEventFunctions
{
    private readonly ILogger<ProductEventFunctions> _logger;
    private readonly ProductEventHandler _productEventHandler;

    public ProductEventFunctions(
        ILogger<ProductEventFunctions> logger,
        ProductEventHandler productEventHandler)
    {
        _logger = logger;
        _productEventHandler = productEventHandler;
    }

    [Function("ProductCreatedEventHandler")]
    public async Task HandleProductCreated(
        [ServiceBusTrigger("events-topic", "orders-service-subscription", 
            Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions)
    {
        try
        {
            _logger.LogInformation("Processing ProductCreated event: {MessageId}", message.MessageId);

            // Check if this is a ProductCreatedEvent
            if (message.Subject != nameof(ProductCreatedEvent))
            {
                _logger.LogDebug("Skipping message with subject {Subject}", message.Subject);
                await messageActions.CompleteMessageAsync(message);
                return;
            }

            var eventData = JsonSerializer.Deserialize<ProductCreatedEvent>(message.Body.ToString());
            
            if (eventData == null)
            {
                _logger.LogError("Failed to deserialize ProductCreatedEvent");
                await messageActions.DeadLetterMessageAsync(message, 
                    propertiesToModify: new Dictionary<string, object> 
                    { 
                        { "DeadLetterReason", "DeserializationError" },
                        { "DeadLetterErrorDescription", "Failed to deserialize event" }
                    });
                return;
            }

            await _productEventHandler.HandleProductCreated(eventData);
            
            await messageActions.CompleteMessageAsync(message);
            
            _logger.LogInformation(
                "Successfully processed ProductCreated event for Product ID: {ProductId}",
                eventData.ProductId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing ProductCreated event: {MessageId}", message.MessageId);
            
            // Let the message go back to the queue for retry
            await messageActions.AbandonMessageAsync(message);
            throw;
        }
    }

    [Function("ProductUpdatedEventHandler")]
    public async Task HandleProductUpdated(
        [ServiceBusTrigger("events-topic", "orders-service-subscription",
            Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions)
    {
        try
        {
            _logger.LogInformation("Processing ProductUpdated event: {MessageId}", message.MessageId);

            // Check if this is a ProductUpdatedEvent
            if (message.Subject != nameof(ProductUpdatedEvent))
            {
                _logger.LogDebug("Skipping message with subject {Subject}", message.Subject);
                await messageActions.CompleteMessageAsync(message);
                return;
            }

            var eventData = JsonSerializer.Deserialize<ProductUpdatedEvent>(message.Body.ToString());
            
            if (eventData == null)
            {
                _logger.LogError("Failed to deserialize ProductUpdatedEvent");
                await messageActions.DeadLetterMessageAsync(message,
                    propertiesToModify: new Dictionary<string, object>
                    {
                        { "DeadLetterReason", "DeserializationError" },
                        { "DeadLetterErrorDescription", "Failed to deserialize event" }
                    });
                return;
            }

            await _productEventHandler.HandleProductUpdated(eventData);
            
            await messageActions.CompleteMessageAsync(message);
            
            _logger.LogInformation(
                "Successfully processed ProductUpdated event for Product ID: {ProductId}",
                eventData.ProductId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing ProductUpdated event: {MessageId}", message.MessageId);
            
            await messageActions.AbandonMessageAsync(message);
            throw;
        }
    }
}
