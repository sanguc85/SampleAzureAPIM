# Azure Service Bus & Azure Functions Migration Guide

## Overview

This guide walks through migrating from an in-memory event bus to Azure Service Bus with Azure Functions.

### Architecture Before
```
???????????????????      ???????????????????
?  Products.API   ?      ?   Orders.API    ?
?                 ?      ?                 ?
?  ?????????????  ?      ?  ?????????????  ?
?  ? Publisher ?  ?      ?  ? Subscriber?  ?
?  ?????????????  ?      ?  ?????????????  ?
?        ?        ?      ?        ?        ?
?        ??????????????????????????        ?
?                 ?      ?                 ?
?    In-Memory    ?      ?   In-Process    ?
?    Event Bus    ?      ?  Event Handler  ?
???????????????????      ???????????????????
```

### Architecture After
```
???????????????????      ????????????????????????      ???????????????????
?  Products.API   ?      ?  Azure Service Bus   ?      ? Azure Functions ?
?                 ?      ?                      ?      ?                 ?
?  ?????????????  ?      ?  ????????????????   ?      ?  ?????????????  ?
?  ? Publisher ?????????>?  ?    Topic     ?   ?      ?  ?  Handler  ?  ?
?  ?????????????  ?      ?  ?              ?   ?      ?  ? (Serverless)? ?
?                 ?      ?  ?  ??????????  ?   ?      ?  ?????????????  ?
???????????????????      ?  ?  ?  Sub   ?????????????>?        ?        ?
                         ?  ?  ??????????  ?   ?      ?  Updates Cache  ?
                         ?  ????????????????   ?      ?        ?        ?
                         ?   Durable Messaging ?      ?        ?        ?
                         ????????????????????????      ?  ?????????????  ?
                                                       ?  ?Orders DB/ ?  ?
                                                       ?  ?   Cache   ?  ?
                                                       ?  ?????????????  ?
                                                       ???????????????????
```

## Benefits of Migration

### 1. **Durability**
- ? Events survive application restarts
- ? No data loss during deployments
- ? Built-in dead letter queues

### 2. **Scalability**
- ? Independent scaling of publishers and subscribers
- ? Azure Functions auto-scale based on queue depth
- ? Handle millions of events per hour

### 3. **Reliability**
- ? Automatic retries with exponential backoff
- ? Poison message handling
- ? 99.9% SLA from Azure

### 4. **Decoupling**
- ? Services can be deployed independently
- ? Add new subscribers without changing publishers
- ? Multiple languages/platforms can subscribe

## Migration Steps

### Step 1: Add NuGet Packages

**Products.API.csproj and Orders.API.csproj:**
```xml
<PackageReference Include="Azure.Messaging.ServiceBus" Version="7.18.0" />
```

**EventHandlers.Functions.csproj:**
```xml
<PackageReference Include="Microsoft.Azure.Functions.Worker" Version="1.23.0" />
<PackageReference Include="Microsoft.Azure.Functions.Worker.Extensions.ServiceBus" Version="5.20.0" />
```

### Step 2: Implement Azure Service Bus Publisher

See `Shared/EventBus/AzureServiceBusEventBus.cs` for complete implementation.

Key features:
- Serializes events to JSON
- Sets message properties for filtering
- Handles errors with logging
- Disposes resources properly

### Step 3: Update Configuration

Add to appsettings.json:
```json
{
  "AzureServiceBus": {
    "ConnectionString": "Endpoint=sb://...",
    "TopicName": "events-topic"
  },
  "UseAzureServiceBus": true
}
```

### Step 4: Create Azure Functions Project

See `EventHandlers.Functions/` for complete implementation.

Structure:
```
EventHandlers.Functions/
??? EventHandlers.Functions.csproj
??? Program.cs                      # DI setup
??? ProductEventFunctions.cs        # Event handlers
??? host.json                       # Function config
??? local.settings.json             # Local config
```

### Step 5: Deploy Infrastructure

```bash
# Deploy to Azure
az deployment group create \
  --resource-group rg-eventsystem-dev \
  --template-file infrastructure/main.bicep
```

This creates:
- Service Bus namespace
- Topic: `events-topic`
- Subscription: `orders-service-subscription`
- Function App with managed identity
- Application Insights for monitoring
- Storage account for Functions

### Step 6: Deploy Azure Functions

```bash
cd EventHandlers.Functions
func azure functionapp publish eventsystem-func-dev
```

### Step 7: Update Products.API

The API now uses conditional registration:
```csharp
if (builder.Configuration.GetValue<bool>("UseAzureServiceBus", false))
{
    // Use Azure Service Bus
}
else
{
    // Use in-memory (for local dev)
}
```

### Step 8: Remove In-Process Handlers from Orders.API

**Before:**
```csharp
// Orders.API/Program.cs
var eventBus = app.Services.GetRequiredService<IEventBus>();
var productEventHandler = app.Services.GetRequiredService<ProductEventHandler>();

eventBus.Subscribe<ProductCreatedEvent>(productEventHandler.HandleProductCreated);
eventBus.Subscribe<ProductUpdatedEvent>(productEventHandler.HandleProductUpdated);
```

**After:**
```csharp
// No subscription needed - Azure Functions handle events
// ProductEventHandler can still be used by Functions
```

## Testing Strategy

### 1. Local Development (In-Memory)
```bash
# Use in-memory event bus for fast feedback
UseAzureServiceBus=false dotnet run
```

### 2. Integration Testing (Azure Service Bus)
```bash
# Use real Service Bus, run Functions locally
UseAzureServiceBus=true dotnet run
func start  # In EventHandlers.Functions directory
```

### 3. Production
Both APIs and Functions deployed to Azure.

## Message Flow

### 1. Product Created
```
1. POST /api/products
   ??> ProductService.CreateAsync()
       ??> eventBus.PublishAsync(ProductCreatedEvent)
           ??> Azure Service Bus Topic
               ??> Subscription (filtered by EventType)
                   ??> Azure Function Triggered
                       ??> ProductEventHandler.HandleProductCreated()
                           ??> Update local product cache
```

### 2. Order Created
```
1. POST /api/orders
   ??> OrderService.CreateAsync()
       ??> Check product cache (populated by Functions)
       ??> eventBus.PublishAsync(OrderCreatedEvent)
           ??> Azure Service Bus Topic
               ??> (Could trigger inventory Functions, etc.)
```

## Subscription Filters

Azure Service Bus allows filtering at the subscription level:

```bicep
// Only receive Product events
sqlFilter: {
  sqlExpression: 'EventType IN (\'ProductCreatedEvent\', \'ProductUpdatedEvent\')'
}
```

This means:
- ? Only relevant events trigger Functions
- ? Reduced compute costs
- ? Better separation of concerns

## Error Handling

### 1. Transient Errors
```csharp
// Function automatically retries
await messageActions.AbandonMessageAsync(message);
```

### 2. Permanent Errors
```csharp
// Move to dead letter queue
await messageActions.DeadLetterMessageAsync(message, "Error", "Details");
```

### 3. Dead Letter Queue Monitoring
```kusto
// Application Insights query
ServiceBusReceiverLogs
| where DeadLetterReason != ""
| summarize count() by DeadLetterReason
```

## Performance Considerations

### Service Bus
- **Standard tier**: 1000 messages/second
- **Premium tier**: 40,000+ messages/second
- **Message size**: Up to 256 KB (Standard), 1 MB (Premium)

### Azure Functions
- **Consumption plan**: Scale to 200 instances
- **Premium plan**: Pre-warmed instances, no cold start
- **Dedicated plan**: Predictable pricing

### Optimization Tips
1. **Batch messages** when publishing multiple events
2. **Use sessions** for ordered processing
3. **Prefetch messages** in Functions (MaxMessageCount)
4. **Async/await** properly to avoid thread exhaustion

## Cost Estimation

### Development Environment
- Service Bus Standard: ~$10/month
- Functions Consumption: ~$0 (free tier)
- Storage: ~$1/month
- **Total: ~$11/month**

### Production (Medium Traffic)
- Service Bus Standard: ~$10/month + operations
- Functions Consumption: ~$20/month (1M executions)
- Application Insights: ~$5/month
- **Total: ~$35-50/month**

## Monitoring Dashboard

Key metrics to track:

1. **Service Bus**
   - Active messages
   - Dead letter messages
   - Incoming/outgoing message rate
   - Throttled requests

2. **Azure Functions**
   - Execution count
   - Execution duration
   - Error rate
   - Memory usage

3. **Application Insights**
   - End-to-end transaction tracing
   - Dependency calls
   - Exception tracking

## Security Best Practices

### 1. Use Managed Identity
```bicep
identity: {
  type: 'SystemAssigned'
}
```

### 2. Least Privilege Access
- Functions only need `Listen` permission on subscription
- Publishers need `Send` permission on topic

### 3. Encrypt at Rest
```bicep
properties: {
  encryption: {
    keySource: 'Microsoft.ServiceBus'
  }
}
```

### 4. Network Isolation
- Enable virtual network integration
- Use private endpoints for Service Bus

## Rollback Plan

If issues occur:

1. **Quick rollback**: Set `UseAzureServiceBus=false`
2. **Redeploy**: Previous version of APIs
3. **Drain messages**: Process remaining Service Bus messages
4. **Clean up**: Delete Azure resources

## Next Steps

### Phase 1: Basic Migration ?
- [x] Implement Azure Service Bus event bus
- [x] Create Azure Functions
- [x] Deploy infrastructure
- [x] Basic monitoring

### Phase 2: Advanced Features
- [ ] Add more event types (OrderCancelled, StockUpdated)
- [ ] Implement message sessions for ordering
- [ ] Add duplicate detection
- [ ] Circuit breaker pattern

### Phase 3: Production Hardening
- [ ] Load testing
- [ ] Chaos engineering (failure injection)
- [ ] Multi-region deployment
- [ ] Disaster recovery plan

## Common Issues & Solutions

### Issue 1: Cold Start in Functions
**Solution**: Use Premium plan or keep-warm pattern

### Issue 2: Message Duplication
**Solution**: Enable duplicate detection or implement idempotency

### Issue 3: Ordering Issues
**Solution**: Use Service Bus sessions with SessionId

### Issue 4: High Costs
**Solution**: Optimize message size, reduce logging, use auto-scale

## Resources

- [Azure Service Bus Documentation](https://docs.microsoft.com/azure/service-bus-messaging/)
- [Azure Functions Service Bus Trigger](https://docs.microsoft.com/azure/azure-functions/functions-bindings-service-bus-trigger)
- [Event-Driven Architecture Patterns](https://docs.microsoft.com/azure/architecture/guide/architecture-styles/event-driven)

## Support

For questions or issues:
1. Check Application Insights logs
2. Review Service Bus metrics
3. Enable diagnostic logs
4. Contact Azure Support
