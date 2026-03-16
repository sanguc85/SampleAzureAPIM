# Azure Service Bus Event-Driven Architecture Deployment Guide

## Prerequisites
- Azure CLI installed
- Azure subscription
- .NET 8 SDK or later
- Azure Functions Core Tools

## Step 1: Deploy Azure Infrastructure

### Login to Azure
```bash
az login
az account set --subscription "YOUR_SUBSCRIPTION_ID"
```

### Create Resource Group
```bash
az group create --name rg-eventsystem-dev --location eastus
```

### Deploy Bicep Template
```bash
az deployment group create \
  --resource-group rg-eventsystem-dev \
  --template-file infrastructure/main.bicep \
  --parameters infrastructure/main.parameters.json
```

### Get Connection String
```bash
az servicebus namespace authorization-rule keys list \
  --resource-group rg-eventsystem-dev \
  --namespace-name eventsystem-sb-dev \
  --name RootManageSharedAccessKey \
  --query primaryConnectionString \
  --output tsv
```

## Step 2: Configure Applications

### Update Products.API appsettings.json
```json
{
  "AzureServiceBus": {
    "ConnectionString": "Endpoint=sb://eventsystem-sb-dev.servicebus.windows.net/...",
    "TopicName": "events-topic"
  },
  "UseAzureServiceBus": true
}
```

### Update Orders.API appsettings.json
Same as above.

## Step 3: Deploy Azure Functions

### Build the Function App
```bash
cd EventHandlers.Functions
dotnet build --configuration Release
```

### Deploy to Azure
```bash
func azure functionapp publish eventsystem-func-dev
```

Or use Visual Studio:
1. Right-click on EventHandlers.Functions project
2. Select "Publish"
3. Choose "Azure"
4. Select your Function App
5. Click "Publish"

## Step 4: Test the Setup

### Run Products.API
```bash
cd Products.API
dotnet run
```

### Create a Product
```bash
curl -X POST http://localhost:5001/api/products \
  -H "Content-Type: application/json" \
  -d '{
    "name": "Test Product",
    "price": 29.99,
    "stock": 100
  }'
```

### Monitor Azure Functions
```bash
# View function logs
func azure functionapp logstream eventsystem-func-dev
```

Or in Azure Portal:
1. Go to your Function App
2. Click "Monitor" > "Logs"
3. Watch for incoming events

## Step 5: Verify Event Flow

1. **Products.API publishes event** to Azure Service Bus topic
2. **Azure Service Bus** routes message to subscription based on filters
3. **Azure Function** is triggered by new message in subscription
4. **Function processes** the event and updates local cache

## Azure Portal Verification

### Check Service Bus Metrics
1. Go to Azure Portal
2. Navigate to your Service Bus namespace
3. Click "Metrics"
4. Add metrics:
   - Incoming Messages
   - Outgoing Messages
   - Active Messages

### Check Function Execution
1. Go to your Function App
2. Click "Functions"
3. Select "ProductCreatedEventHandler"
4. View "Monitor" tab for execution history

## Local Development with Azure Service Bus

### Option 1: Use Azure Service Bus (Recommended)
Update `local.settings.json` with real connection string:
```json
{
  "ServiceBusConnection": "Endpoint=sb://..."
}
```

### Option 2: Use Service Bus Emulator (Preview)
```bash
docker run -p 5672:5672 mcr.microsoft.com/azure-messaging/servicebus-emulator:latest
```

## Troubleshooting

### Issue: Messages not being received
- Check subscription filters in Azure Portal
- Verify connection string is correct
- Check Service Bus namespace firewall rules

### Issue: Functions not triggering
- Verify `ServiceBusConnection` app setting
- Check function logs for errors
- Ensure subscription has messages

### Issue: Dead letter queue filling up
- Check function error logs
- Verify message format matches event schema
- Increase `maxDeliveryCount` if needed

## Cost Optimization

### Development
- Use Standard tier Service Bus
- Use Consumption plan for Functions
- Delete resources when not in use

### Production
- Consider Premium tier for high throughput
- Use dedicated App Service Plan for predictable costs
- Enable auto-scale for Functions

## Monitoring and Alerts

### Set up Alerts
```bash
# Alert on dead letter messages
az monitor metrics alert create \
  --name "ServiceBus-DeadLetters" \
  --resource-group rg-eventsystem-dev \
  --scopes /subscriptions/YOUR_SUB/resourceGroups/rg-eventsystem-dev/providers/Microsoft.ServiceBus/namespaces/eventsystem-sb-dev \
  --condition "avg DeadletteredMessages > 10" \
  --description "Alert when dead letter queue has more than 10 messages"
```

### Application Insights Queries
```kusto
// Failed function executions
requests
| where success == false
| where name startswith "ProductCreated"
| summarize count() by name, resultCode
```

## Clean Up Resources

```bash
az group delete --name rg-eventsystem-dev --yes --no-wait
```
