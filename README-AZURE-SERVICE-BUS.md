# Azure Service Bus & Azure Functions - Complete Implementation

This implementation provides a production-ready, cloud-native event-driven architecture using **Azure Service Bus** and **Azure Functions**.

## ?? What You Get

### ? **All 4 Scenarios Covered**

1. **? Setting up Azure Service Bus** - Topics, subscriptions, and publishers configured
2. **? Creating Azure Functions** - Serverless event handlers with auto-scaling
3. **? Infrastructure as Code** - Complete Bicep templates for all Azure resources
4. **? Full Migration Guide** - Step-by-step implementation with all code

## ?? Complete File Structure

```
YourProject/
??? Shared/
?   ??? EventBus/
?       ??? IEventBus.cs                           # Interface
?       ??? InMemoryEventBus.cs                    # Development
?       ??? AzureServiceBusEventBus.cs             # ? NEW: Production
?
??? Products.API/
?   ??? Program.cs                                 # ?? UPDATED: Conditional registration
?   ??? appsettings.json                           # ?? UPDATED: Azure config
?
??? Orders.API/
?   ??? Program.cs                                 # ?? UPDATED: Remove subscriptions
?   ??? appsettings.json                           # ?? UPDATED: Azure config
?
??? EventHandlers.Functions/                       # ? NEW: Azure Functions project
?   ??? EventHandlers.Functions.csproj
?   ??? Program.cs                                 # DI setup
?   ??? ProductEventFunctions.cs                   # Event handlers
?   ??? host.json
?   ??? local.settings.json
?
??? infrastructure/                                # ? NEW: Infrastructure as Code
?   ??? main.bicep                                 # Azure resources
?   ??? main.parameters.json                       # Parameters
?   ??? README.md                                  # Deployment guide
?
??? deploy-azure.ps1                               # ? NEW: Automated deployment
??? MIGRATION-GUIDE.md                             # ? NEW: Complete walkthrough
??? AZURE-QUICKSTART.md                            # ? NEW: Quick reference
??? AZURE-SECRETS.md                               # ? NEW: Security guide
```

## ?? Quick Start (Choose Your Path)

### Path 1: Automated (Recommended - 5 Minutes)

```powershell
# 1. Deploy everything to Azure
./deploy-azure.ps1 -ResourceGroupName "rg-myapp-dev" -Location "eastus"

# 2. Deploy Functions
cd EventHandlers.Functions
func azure functionapp publish eventsystem-func-dev

# 3. Run Products API
cd ../Products.API
dotnet run

# 4. Test it
curl -X POST http://localhost:5001/api/products \
  -H "Content-Type: application/json" \
  -d '{"name":"Test Product","price":29.99,"stock":100}'

# 5. Watch Function logs
func azure functionapp logstream eventsystem-func-dev
```

### Path 2: Manual (Step-by-Step - 15 Minutes)

See **`MIGRATION-GUIDE.md`** for complete instructions.

### Path 3: Local Development Only

```bash
# No Azure needed - use in-memory event bus
# appsettings.json: "UseAzureServiceBus": false
cd Products.API
dotnet run
```

## ?? Documentation Index

| Document | Purpose | Time to Read |
|----------|---------|--------------|
| **AZURE-QUICKSTART.md** | Quick reference & architecture | 10 min |
| **MIGRATION-GUIDE.md** | Complete migration walkthrough | 30 min |
| **infrastructure/README.md** | Azure deployment details | 15 min |
| **AZURE-SECRETS.md** | Security & connection strings | 5 min |

## ??? Architecture

### Before (In-Memory)
```
Products.API ??[In-Memory]??> Orders.API (same process)
```

### After (Azure Service Bus + Functions)
```
Products.API 
    ?
    ???[Publish]??> Azure Service Bus Topic
                          ?
                          ???[Subscription]??> Azure Function
                                                      ?
                                                      ???> Orders.API Cache
```

## ?? Key Features Implemented

### 1. Azure Service Bus Publisher (`Shared/EventBus/AzureServiceBusEventBus.cs`)
- ? Publishes events to Service Bus topic
- ? JSON serialization
- ? Message properties for filtering
- ? Error handling and logging
- ? Proper resource disposal

### 2. Azure Functions Event Handlers (`EventHandlers.Functions/`)
- ? ServiceBus trigger binding
- ? Automatic retries
- ? Dead letter queue handling
- ? Message filtering by event type
- ? Deserialization and validation
- ? Dependency injection

### 3. Infrastructure as Code (`infrastructure/main.bicep`)
- ? Service Bus namespace (Standard tier)
- ? Topic: `events-topic`
- ? Subscription: `orders-service-subscription`
- ? SQL filters for event routing
- ? Function App (Consumption plan)
- ? Storage Account
- ? Application Insights
- ? All with best practices

### 4. Flexible Configuration
- ? Toggle between in-memory and Azure Service Bus
- ? Environment-based configuration
- ? User Secrets support
- ? Managed Identity ready

## ?? How It Works

### Message Flow

```mermaid
sequenceDiagram
    participant Client
    participant ProductsAPI
    participant ServiceBus
    participant Function
    participant OrdersCache

    Client->>ProductsAPI: POST /api/products
    ProductsAPI->>ProductsAPI: Create product
    ProductsAPI->>ServiceBus: Publish ProductCreatedEvent
    ServiceBus->>ServiceBus: Route to subscription (filter)
    ServiceBus->>Function: Trigger function
    Function->>Function: Deserialize event
    Function->>OrdersCache: Update product cache
    Function->>ServiceBus: Complete message
    ProductsAPI->>Client: 201 Created
```

### Code Example

**Publishing (Products.API):**
```csharp
await _eventBus.PublishAsync(new ProductCreatedEvent
{
    ProductId = product.Id,
    Name = product.Name,
    Price = product.Price,
    Stock = product.Stock
});
```

**Consuming (Azure Function):**
```csharp
[Function("ProductCreatedEventHandler")]
public async Task HandleProductCreated(
    [ServiceBusTrigger("events-topic", "orders-service-subscription")] 
    ServiceBusReceivedMessage message)
{
    var @event = JsonSerializer.Deserialize<ProductCreatedEvent>(message.Body);
    await _handler.HandleProductCreated(@event);
    await messageActions.CompleteMessageAsync(message);
}
```

## ??? Development Workflow

### Local Development
```bash
# Option 1: In-memory (fastest)
# appsettings.json: "UseAzureServiceBus": false
dotnet run

# Option 2: Azure Service Bus + Local Functions
# appsettings.json: "UseAzureServiceBus": true
# Terminal 1:
cd EventHandlers.Functions
func start

# Terminal 2:
cd Products.API
dotnet run
```

### Testing
```bash
# Create product
curl -X POST http://localhost:5001/api/products \
  -H "Content-Type: application/json" \
  -d '{"name":"Widget","price":19.99,"stock":50}'

# Check if event was processed (watch Function terminal)
```

### Deployment
```bash
# Deploy infrastructure
./deploy-azure.ps1

# Deploy Functions
cd EventHandlers.Functions
func azure functionapp publish eventsystem-func-dev

# Deploy APIs (your existing process)
```

## ?? Monitoring

### Azure Portal
1. **Service Bus**
   - Navigate to Service Bus namespace
   - View metrics: Incoming/Outgoing messages
   - Check dead letter queues

2. **Function App**
   - Navigate to Function App
   - View function executions
   - Check logs and errors

3. **Application Insights**
   - End-to-end transaction tracing
   - Performance metrics
   - Custom queries

### Example Queries (Application Insights)
```kusto
// Recent function executions
requests
| where timestamp > ago(1h)
| where name contains "ProductCreated"
| summarize count() by success

// Errors
exceptions
| where timestamp > ago(1h)
| project timestamp, outerMessage, innermostMessage
```

## ?? Cost Estimate

### Development
- **Service Bus Standard**: ~$10/month
- **Functions Consumption**: ~$0 (free tier)
- **Storage**: ~$1/month
- **Application Insights**: ~$0 (free tier)
- **Total: ~$11/month**

### Production (Medium Traffic)
- **Service Bus Standard**: ~$15/month
- **Functions**: ~$20/month (1M executions)
- **Storage**: ~$2/month
- **Application Insights**: ~$10/month
- **Total: ~$47/month**

## ?? Security

### Development
- ? Connection strings in `local.settings.json` (gitignored)
- ? User Secrets for APIs
- ? Never commit secrets

### Production
- ? Managed Identity (no connection strings!)
- ? Azure Key Vault integration
- ? Network isolation
- ? TLS 1.2+ enforced

See **`AZURE-SECRETS.md`** for details.

## ?? Common Issues & Solutions

| Issue | Solution |
|-------|----------|
| Messages not appearing | Check connection string, topic name |
| Functions not triggering | Verify ServiceBusConnection setting |
| Dead letter queue filling | Check function logs for errors |
| High costs | Review message size, enable auto-scale |
| Cold start latency | Consider Premium plan |

See **`MIGRATION-GUIDE.md`** Section: "Common Issues & Solutions" for more.

## ?? Next Steps

### Phase 1: Basic (Completed ?)
- [x] Implement Azure Service Bus event bus
- [x] Create Azure Functions for event handling
- [x] Deploy infrastructure with Bicep
- [x] Set up monitoring

### Phase 2: Advanced Features
- [ ] Add more event types (OrderCreated, StockUpdated)
- [ ] Implement message sessions for ordering guarantees
- [ ] Add duplicate detection
- [ ] Implement saga pattern for distributed transactions

### Phase 3: Production Hardening
- [ ] Load testing with Apache JMeter
- [ ] Chaos engineering (failure injection)
- [ ] Multi-region deployment
- [ ] Disaster recovery plan
- [ ] Cost optimization review

## ?? Learning Resources

- **Azure Service Bus**: https://docs.microsoft.com/azure/service-bus-messaging/
- **Azure Functions**: https://docs.microsoft.com/azure/azure-functions/
- **Event-Driven Architecture**: https://docs.microsoft.com/azure/architecture/guide/architecture-styles/event-driven
- **Bicep**: https://docs.microsoft.com/azure/azure-resource-manager/bicep/

## ?? Support

### Getting Help
1. Check the documentation files in this repo
2. Review Azure Portal metrics and logs
3. Check Application Insights for detailed tracing
4. Search Azure documentation
5. Azure Support (if you have a support plan)

### Debugging Checklist
- [ ] Connection strings are correct
- [ ] Topic and subscription names match
- [ ] Functions have correct app settings
- [ ] No firewall blocking connections
- [ ] Check Service Bus metrics
- [ ] Review Function logs
- [ ] Check Application Insights

## ?? Summary

You now have a **complete, production-ready event-driven architecture** with:

? **Durable messaging** - Events survive restarts  
? **Auto-scaling** - Functions scale based on demand  
? **Monitoring** - Full observability with Application Insights  
? **Infrastructure as Code** - Repeatable deployments  
? **Error handling** - Retries and dead letter queues  
? **Security** - Managed Identity support  
? **Development flexibility** - Works locally with in-memory bus  

## ?? Ready to Deploy?

```powershell
# One command to rule them all
./deploy-azure.ps1

# Then deploy your Functions
cd EventHandlers.Functions
func azure functionapp publish eventsystem-func-dev
```

**Happy coding! ??**

---

*For detailed instructions, see the individual documentation files.*
