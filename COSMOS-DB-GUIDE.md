# Cosmos DB Integration Guide

This guide explains how to use Azure Cosmos DB with your event-driven microservices application.

## Overview

The application now supports two storage modes:
- **In-Memory** (default for local development)
- **Azure Cosmos DB** (for production)

## Architecture

```
Products.API ? Cosmos DB (products container)
Orders.API ? Cosmos DB (orders container)
```

Both use the **Repository Pattern** for data access, making it easy to switch between implementations.

## Local Development (In-Memory)

By default, the application uses in-memory storage:

```json
{
  "UseCosmosDb": false
}
```

No additional setup required. Data is lost when the application restarts.

## Production (Cosmos DB)

### 1. Create Cosmos DB Account

```bash
# Using Azure CLI
az cosmosdb create \
  --name your-cosmosdb-account \
  --resource-group your-resource-group \
  --default-consistency-level Session \
  --locations regionName=eastus failoverPriority=0
```

### 2. Get Connection String

```bash
az cosmosdb keys list \
  --name your-cosmosdb-account \
  --resource-group your-resource-group \
  --type connection-strings \
  --query "connectionStrings[0].connectionString" \
  --output tsv
```

### 3. Update Configuration

**Products.API/appsettings.json:**
```json
{
  "UseCosmosDb": true,
  "CosmosDb": {
    "ConnectionString": "AccountEndpoint=https://...;AccountKey=...;",
    "DatabaseName": "EventDrivenDb",
    "ProductsContainerName": "products"
  }
}
```

**Orders.API/appsettings.json:**
```json
{
  "UseCosmosDb": true,
  "CosmosDb": {
    "ConnectionString": "AccountEndpoint=https://...;AccountKey=...;",
    "DatabaseName": "EventDrivenDb",
    "OrdersContainerName": "orders"
  }
}
```

### 4. Database & Containers

The application **automatically creates**:
- Database: `EventDrivenDb`
- Containers: `products` and `orders`
- Partition key: `/id`

## Data Model Changes

### Before (In-Memory)
```csharp
public class Product
{
    public int Id { get; set; }  // Sequential integer
    // ...
}
```

### After (Cosmos DB Compatible)
```csharp
public class Product
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();  // GUID string
    
    [JsonProperty("productId")]
    public int ProductId { get; set; }  // Business ID
    
    // ... other properties
}
```

**Why two IDs?**
- `Id` (string): Cosmos DB document ID (unique partition key)
- `ProductId` (int): Business logic ID (used in APIs, events)

## Repository Pattern

### Interface
```csharp
public interface IRepository<T> where T : class
{
    Task<T?> GetByIdAsync(string id);
    Task<IEnumerable<T>> GetAllAsync();
    Task<T> CreateAsync(T entity);
    Task<T?> UpdateAsync(string id, T entity);
    Task<bool> DeleteAsync(string id);
}
```

### Implementations
- **`CosmosDbRepository<T>`**: Talks to Azure Cosmos DB
- **`InMemoryRepository<T>`**: In-memory dictionary (development)

## Cost Optimization

### Provisioned Throughput
Cosmos DB charges for:
1. **Request Units (RU/s)**: Throughput capacity
2. **Storage**: Data + indexes

### Development Recommendations
- Use **Free Tier** (400 RU/s free per account)
- Use **Serverless** mode for low traffic
- Switch to **Autoscale** for production

### Free Tier Setup
```bash
az cosmosdb create \
  --name your-cosmosdb-account \
  --resource-group your-resource-group \
  --enable-free-tier true
```

### Serverless Setup
```bash
az cosmosdb create \
  --name your-cosmosdb-account \
  --resource-group your-resource-group \
  --capabilities EnableServerless
```

## Querying

### Get by Business ID (ProductId/OrderId)
```csharp
// Service layer handles the conversion
var products = await _repository.GetAllAsync();
var product = products.FirstOrDefault(p => p.ProductId == id);
```

### Optimize with Cosmos DB Queries
For production, consider adding query methods to repository:

```csharp
public interface IRepository<T>
{
    Task<T?> QuerySingleAsync(string query, Dictionary<string, object> parameters);
    Task<IEnumerable<T>> QueryAsync(string query, Dictionary<string, object> parameters);
}
```

Then use SQL queries:
```csharp
var query = "SELECT * FROM c WHERE c.productId = @productId";
var parameters = new Dictionary<string, object> { { "@productId", id } };
var product = await _repository.QuerySingleAsync(query, parameters);
```

## Monitoring

### Azure Portal
1. Navigate to your Cosmos DB account
2. Check **Metrics** for:
   - Request Units consumed
   - Throttling events
   - Storage usage

### Application Insights
Enable logging to track:
- Query performance
- Throttling (429 errors)
- Latency

## Troubleshooting

### Error: "Resource with specified id or name already exists"
**Cause**: Trying to create a document with duplicate `id`

**Solution**: Ensure `Id` is unique (GUID by default)

### Error: "Request rate is large (429)"
**Cause**: Exceeded provisioned RU/s

**Solutions**:
- Increase RU/s
- Implement retry logic
- Use autoscale

### Error: "Connection string not configured"
**Cause**: `UseCosmosDb: true` but connection string is placeholder

**Solution**: Update `appsettings.json` with actual connection string

## Migration from In-Memory to Cosmos DB

### Step 1: Enable Cosmos DB
```json
{
  "UseCosmosDb": true,
  "CosmosDb": {
    "ConnectionString": "<your-connection-string>"
  }
}
```

### Step 2: Restart Application
- Database and containers are created automatically
- No data is preserved (in-memory data is lost)

### Step 3: Re-seed Data
Use API endpoints to create initial products:

```bash
POST http://localhost:5001/api/products
Content-Type: application/json

{
  "name": "Laptop",
  "description": "High-performance laptop",
  "price": 999.99,
  "stock": 50
}
```

## Infrastructure as Code

Add to `infrastructure/main.bicep`:

```bicep
resource cosmosAccount 'Microsoft.DocumentDB/databaseAccounts@2023-04-15' = {
  name: 'cosmos-${uniqueString(resourceGroup().id)}'
  location: location
  kind: 'GlobalDocumentDB'
  properties: {
    databaseAccountOfferType: 'Standard'
    enableFreeTier: true
    capabilities: [
      { name: 'EnableServerless' }
    ]
    locations: [
      {
        locationName: location
        failoverPriority: 0
      }
    ]
  }
}

resource database 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases@2023-04-15' = {
  parent: cosmosAccount
  name: 'EventDrivenDb'
  properties: {
    resource: {
      id: 'EventDrivenDb'
    }
  }
}

resource productsContainer 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers@2023-04-15' = {
  parent: database
  name: 'products'
  properties: {
    resource: {
      id: 'products'
      partitionKey: {
        paths: ['/id']
        kind: 'Hash'
      }
    }
  }
}

resource ordersContainer 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers@2023-04-15' = {
  parent: database
  name: 'orders'
  properties: {
    resource: {
      id: 'orders'
      partitionKey: {
        paths: ['/id']
        kind: 'Hash'
      }
    }
  }
}

output cosmosConnectionString string = cosmosAccount.listConnectionStrings().connectionStrings[0].connectionString
```

## Next Steps

1. ? **Done**: Repository pattern implemented
2. ? **Done**: Cosmos DB integration added
3. **TODO**: Add indexing policies for performance
4. **TODO**: Implement Change Feed for event sourcing
5. **TODO**: Add retry policies for throttling
6. **TODO**: Implement caching layer (Redis)

## References

- [Azure Cosmos DB Documentation](https://learn.microsoft.com/en-us/azure/cosmos-db/)
- [Cosmos DB Best Practices](https://learn.microsoft.com/en-us/azure/cosmos-db/nosql/best-practice-dotnet)
- [Partition Keys](https://learn.microsoft.com/en-us/azure/cosmos-db/partitioning-overview)
