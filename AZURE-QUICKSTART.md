# Azure Service Bus & Azure Functions - Quick Reference

## ?? Files Created

### 1. Event Bus Implementation
- **Shared/EventBus/AzureServiceBusEventBus.cs**
  - Publishes events to Azure Service Bus topic
  - Serializes events to JSON
  - Sets message properties for filtering

### 2. Azure Functions Project
- **EventHandlers.Functions/EventHandlers.Functions.csproj**
- **EventHandlers.Functions/Program.cs** - DI configuration
- **EventHandlers.Functions/ProductEventFunctions.cs** - Event handlers
- **EventHandlers.Functions/host.json** - Function runtime config
- **EventHandlers.Functions/local.settings.json** - Local development config

### 3. Infrastructure as Code
- **infrastructure/main.bicep** - Azure resources definition
- **infrastructure/main.parameters.json** - Deployment parameters
- **infrastructure/README.md** - Detailed deployment guide

### 4. Documentation
- **MIGRATION-GUIDE.md** - Complete migration walkthrough
- **deploy-azure.ps1** - Automated deployment script

## ?? Quick Start (5 Minutes)

### Option 1: Automated Deployment
```powershell
# Run the deployment script
./deploy-azure.ps1 -ResourceGroupName "rg-myapp-dev" -Location "eastus"

# Deploy Functions
cd EventHandlers.Functions
func azure functionapp publish eventsystem-func-dev

# Run API
cd ../Products.API
dotnet run
```

### Option 2: Manual Deployment
```bash
# 1. Deploy infrastructure
az group create --name rg-eventsystem-dev --location eastus
az deployment group create \
  --resource-group rg-eventsystem-dev \
  --template-file infrastructure/main.bicep

# 2. Get connection string
az servicebus namespace authorization-rule keys list \
  --resource-group rg-eventsystem-dev \
  --namespace-name eventsystem-sb-dev \
  --name RootManageSharedAccessKey \
  --query primaryConnectionString -o tsv

# 3. Update appsettings.json with connection string

# 4. Deploy Functions
cd EventHandlers.Functions
func azure functionapp publish eventsystem-func-dev
```

## ??? Architecture

### Components Created
```
???????????????????????????????????????????????????????????????
?                      Azure Cloud                            ?
?                                                             ?
?  ???????????????????????????????????????????????????????   ?
?  ?          Azure Service Bus Namespace                ?   ?
?  ?                                                      ?   ?
?  ?  ??????????????????????????????????????            ?   ?
?  ?  ?  Topic: events-topic               ?            ?   ?
?  ?  ?                                     ?            ?   ?
?  ?  ?  ????????????????????????????????  ?            ?   ?
?  ?  ?  ? Subscription:                ?  ?            ?   ?
?  ?  ?  ? orders-service-subscription  ?  ?            ?   ?
?  ?  ?  ?                              ?  ?            ?   ?
?  ?  ?  ? Filter: ProductEvents        ?  ?            ?   ?
?  ?  ?  ????????????????????????????????  ?            ?   ?
?  ?  ???????????????????????????????????????            ?   ?
?  ????????????????????????????????????????????????????????   ?
?                       ?                                     ?
?  ????????????????????????????????????????????????????????   ?
?  ?         Azure Function App                          ?   ?
?  ?         (Consumption Plan)                          ?   ?
?  ?                                                      ?   ?
?  ?  [ProductCreatedEventHandler]                       ?   ?
?  ?  [ProductUpdatedEventHandler]                       ?   ?
?  ?                                                      ?   ?
?  ?  Auto-scales based on queue depth                   ?   ?
?  ????????????????????????????????????????????????????????   ?
?                                                             ?
?  ????????????????????????????????????????????????????????   ?
?  ?         Application Insights                        ?   ?
?  ?         - Distributed tracing                       ?   ?
?  ?         - Performance monitoring                    ?   ?
?  ?         - Error tracking                            ?   ?
?  ????????????????????????????????????????????????????????   ?
???????????????????????????????????????????????????????????????

         ?                                    ?
         ? Publishes                          ? Updates
         ?                                    ?
         
?????????????????????              ???????????????????
?   Products.API    ?              ?   Orders.API    ?
?                   ?              ?                 ?
? AzureServiceBus   ?              ? Product Cache   ?
? EventBus          ?              ?                 ?
?????????????????????              ???????????????????
```

## ?? Key Configuration

### appsettings.json
```json
{
  "AzureServiceBus": {
    "ConnectionString": "Endpoint=sb://eventsystem-sb-dev.servicebus.windows.net/...",
    "TopicName": "events-topic"
  },
  "UseAzureServiceBus": true
}
```

### Products.API/Program.cs Changes
```csharp
// Conditional registration
if (builder.Configuration.GetValue<bool>("UseAzureServiceBus", false))
{
    // Production: Azure Service Bus
    builder.Services.AddSingleton<IEventBus, AzureServiceBusEventBus>();
}
else
{
    // Development: In-Memory
    builder.Services.AddSingleton<IEventBus, InMemoryEventBus>();
}
```

## ?? Message Flow

### Publishing (Products.API)
```csharp
await _eventBus.PublishAsync(new ProductCreatedEvent
{
    ProductId = 123,
    Name = "Widget",
    Price = 29.99m,
    Stock = 100
});
```

**What Happens:**
1. Event serialized to JSON
2. Sent to Service Bus topic `events-topic`
3. Message has `EventType = "ProductCreatedEvent"` property
4. Service Bus routes to subscriptions based on filters

### Consuming (Azure Function)
```csharp
[ServiceBusTrigger("events-topic", "orders-service-subscription")]
public async Task HandleProductCreated(ServiceBusReceivedMessage message)
{
    var @event = JsonSerializer.Deserialize<ProductCreatedEvent>(message.Body);
    await _handler.HandleProductCreated(@event);
    await messageActions.CompleteMessageAsync(message);
}
```

**What Happens:**
1. Function triggered when message arrives
2. Deserializes JSON to event object
3. Calls existing handler logic
4. Completes message (removes from queue)

## ?? Benefits vs In-Memory

| Feature | In-Memory | Azure Service Bus |
|---------|-----------|-------------------|
| **Durability** | ? Lost on restart | ? Persisted |
| **Scalability** | ? Single instance | ? Multiple instances |
| **Reliability** | ? No retries | ? Auto-retry + DLQ |
| **Decoupling** | ? Same process | ? Separate services |
| **Ordering** | ? FIFO | ? Sessions for FIFO |
| **Cost** | ? Free | ?? ~$10-50/month |
| **Complexity** | ? Simple | ?? More moving parts |

## ?? Monitoring

### Check Service Bus in Portal
1. Go to Azure Portal
2. Navigate to Resource Group
3. Click Service Bus namespace
4. View **Metrics** tab:
   - Incoming Messages
   - Outgoing Messages  
   - Active Messages
   - Dead-letter Messages

### Check Functions in Portal
1. Navigate to Function App
2. Click **Functions** blade
3. Select function (e.g., ProductCreatedEventHandler)
4. View **Monitor** tab for executions

### Application Insights Queries
```kusto
// Recent function executions
requests
| where timestamp > ago(1h)
| where name contains "Product"
| summarize count() by name, success

// Failed executions
exceptions
| where timestamp > ago(1h)
| where outerMessage contains "Product"
| project timestamp, outerMessage, innermostMessage
```

## ?? Testing

### Local Testing (In-Memory)
```bash
# Set UseAzureServiceBus=false in appsettings.json
cd Products.API
dotnet run

# In another terminal
curl -X POST http://localhost:5001/api/products \
  -H "Content-Type: application/json" \
  -d '{"name":"Test","price":29.99,"stock":100}'
```

### Integration Testing (Azure Service Bus)
```bash
# Set UseAzureServiceBus=true in appsettings.json

# Terminal 1: Run Function locally
cd EventHandlers.Functions
func start

# Terminal 2: Run API
cd Products.API
dotnet run

# Terminal 3: Test
curl -X POST http://localhost:5001/api/products \
  -H "Content-Type: application/json" \
  -d '{"name":"Test","price":29.99,"stock":100}'

# Watch Function terminal for event processing logs
```

### Production Testing
```bash
# Both API and Functions deployed to Azure
curl -X POST https://eventsystem-api.azurewebsites.net/api/products \
  -H "Content-Type: application/json" \
  -d '{"name":"Test","price":29.99,"stock":100}'

# Check Application Insights for tracing
```

## ?? Cost Breakdown

### Development
- **Service Bus Standard**: $0.05 per million operations + $10 base = ~$10/month
- **Functions Consumption**: First 1M executions free = $0/month
- **Storage**: $0.02/GB = ~$1/month
- **Application Insights**: 5GB free, then $2.30/GB = ~$0-5/month
- **Total: ~$11-16/month**

### Production (10K events/day)
- **Service Bus**: ~$10 base + operations = ~$15/month
- **Functions**: ~300K executions = ~$6/month
- **Storage**: ~$2/month
- **Application Insights**: ~$10/month
- **Total: ~$33/month**

## ?? Security

### Connection Strings
- ? Never commit to source control
- ? Use Azure Key Vault
- ? Use Managed Identity in production

### Managed Identity Setup
```bicep
resource functionApp 'Microsoft.Web/sites@2023-01-01' = {
  identity: {
    type: 'SystemAssigned'
  }
}

// Grant Function access to Service Bus
resource roleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: serviceBusNamespace
  properties: {
    principalId: functionApp.identity.principalId
    roleDefinitionId: 'Azure Service Bus Data Receiver'
  }
}
```

## ?? Troubleshooting

### Issue: Messages not appearing
**Check:**
1. Connection string is correct
2. Topic name matches (`events-topic`)
3. Check Service Bus metrics for incoming messages
4. Review API logs for publish errors

### Issue: Functions not triggering
**Check:**
1. Subscription has messages (check portal)
2. Function app has correct `ServiceBusConnection` setting
3. Subscription filter isn't too restrictive
4. Check Function logs for errors

### Issue: Messages in Dead Letter Queue
**Check:**
1. Function logs for exceptions
2. Message format matches event schema
3. Deserialization errors
4. Increase max delivery count if needed

## ?? Additional Resources

- **Full Migration Guide**: See `MIGRATION-GUIDE.md`
- **Infrastructure Setup**: See `infrastructure/README.md`
- **Azure Docs**: https://docs.microsoft.com/azure/service-bus-messaging/
- **Function Bindings**: https://docs.microsoft.com/azure/azure-functions/functions-bindings-service-bus

## ?? What You've Built

? **Durable Event Bus** - Events survive restarts  
? **Serverless Handlers** - Auto-scaling event processing  
? **Production-Ready Infrastructure** - Bicep templates  
? **Monitoring & Observability** - Application Insights  
? **Local Development Support** - Works with in-memory too  
? **Error Handling** - Retries and dead letter queues  

## ?? Next Steps

1. **Deploy to Azure** using `deploy-azure.ps1`
2. **Test end-to-end** with real events
3. **Set up monitoring** in Application Insights
4. **Add more events** (OrderCreated, InventoryUpdated, etc.)
5. **Implement advanced patterns** (Saga, CQRS, etc.)

---

**Questions?** Check `MIGRATION-GUIDE.md` for detailed explanations!
