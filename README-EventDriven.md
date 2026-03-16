# Event-Driven Microservices Architecture

## Overview

This solution implements an event-driven architecture where services communicate through events instead of direct HTTP calls.

## Architecture Components

### 1. **Shared Library**
- **Events**: Domain events (ProductCreatedEvent, ProductUpdatedEvent, OrderCreatedEvent)
- **Event Bus**: In-memory event bus for publish/subscribe pattern
- Can be replaced with RabbitMQ, Azure Service Bus, or Kafka for production

### 2. **Products.API** (Port 5001)
- **Publisher**: Publishes events when products are created/updated
- Events published:
  - `ProductCreatedEvent` - When a new product is created
  - `ProductUpdatedEvent` - When a product is updated

### 3. **Orders.API** (Port 5002)
- **Subscriber**: Listens to product events
- **Publisher**: Publishes order events
- **Product Cache**: Maintains local cache of products from events
- Events subscribed:
  - `ProductCreatedEvent` - Updates local product cache
  - `ProductUpdatedEvent` - Updates local product cache
- Events published:
  - `OrderCreatedEvent` - When an order is created

### 4. **API Gateway** (Port 5000)
- Entry point for all client requests
- Routes requests to appropriate services

## How It Works

### Event Flow

```
1. Product Created:
   Products.API ? ProductCreatedEvent ? Orders.API (updates cache)

2. Product Updated:
   Products.API ? ProductUpdatedEvent ? Orders.API (updates cache)

3. Order Created:
   Client ? Orders.API ? Checks local cache ? Creates order ? OrderCreatedEvent
```

### Benefits

? **Loose Coupling**: Services don't directly depend on each other  
? **Eventual Consistency**: Data synchronized through events  
? **Resilience**: Orders.API can work even if Products.API is temporarily down (uses cached data)  
? **Scalability**: Easy to add new subscribers without modifying publishers  
? **Extensibility**: Can replace InMemoryEventBus with RabbitMQ/Azure Service Bus

## Running the Solution

### Prerequisites
- .NET 10 SDK
- Visual Studio 2022 or later

### Steps

1. **Stop any running applications** in Visual Studio

2. **Rebuild the solution**:
   ```bash
   dotnet clean
   dotnet build
   ```

3. **Configure Multiple Startup Projects**:
   - Right-click solution ? Configure Startup Projects
   - Set to Start:
     - Products.API
     - Orders.API
     - APIGateway (optional)

4. **Press F5** to run

### Testing

1. **Create a Product** (Products.API):
   ```
   POST http://localhost:5001/api/products
   {
     "name": "Keyboard",
     "description": "Mechanical keyboard",
     "price": 79.99,
     "stock": 100
   }
   ```
   ? This publishes `ProductCreatedEvent`  
   ? Orders.API receives event and updates cache

2. **Create an Order** (Orders.API):
   ```
   POST http://localhost:5002/api/orders
   {
     "productId": 1,
     "quantity": 2
   }
   ```
   ? Uses cached product data (no HTTP call to Products.API!)  
   ? Publishes `OrderCreatedEvent`

3. **Update a Product** (Products.API):
   ```
   PUT http://localhost:5001/api/products/1
   {
     "price": 89.99
   }
   ```
   ? Publishes `ProductUpdatedEvent`  
   ? Orders.API receives event and updates cache

## Upgrading to Production

To use a real message broker, replace `InMemoryEventBus` with:

### RabbitMQ
```csharp
builder.Services.AddSingleton<IEventBus, RabbitMQEventBus>();
```

### Azure Service Bus
```csharp
builder.Services.AddSingleton<IEventBus, AzureServiceBusEventBus>();
```

The rest of the code remains the same!

## Project Structure

```
??? Shared/
?   ??? Events/
?   ?   ??? IEvent.cs
?   ?   ??? ProductCreatedEvent.cs
?   ?   ??? ProductUpdatedEvent.cs
?   ?   ??? OrderCreatedEvent.cs
?   ??? EventBus/
?       ??? IEventBus.cs
?       ??? InMemoryEventBus.cs
??? Products.API/
?   ??? Services/
?   ?   ??? ProductService.cs (publishes events)
?   ??? Program.cs (registers event bus)
??? Orders.API/
    ??? EventHandlers/
    ?   ??? ProductEventHandler.cs (handles product events)
    ??? Services/
    ?   ??? OrderService.cs (uses cache, publishes events)
    ??? Program.cs (subscribes to events)
```

## Key Differences from HTTP-Based Communication

| HTTP-Based | Event-Driven |
|------------|--------------|
| Synchronous calls | Asynchronous messages |
| Tight coupling | Loose coupling |
| Direct dependencies | Event-based dependencies |
| Immediate consistency | Eventual consistency |
| Service-to-service HTTP | Publish/Subscribe pattern |
| `Orders.API` ? HTTP ? `Products.API` | `Products.API` ? Event ? `Orders.API` |

## Logs

Watch the console output to see events being published and handled:

```
[Products.API] Publishing event ProductCreatedEvent with ID {guid}
[Orders.API] Handling ProductCreatedEvent for Product ID 1
[Orders.API] Product 1 added to cache
```
