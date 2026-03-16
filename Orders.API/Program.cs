using Orders.API.Services;
using Orders.API.Models;
using Orders.API.EventHandlers;
using Shared.EventBus;
using Shared.Events;
using Shared.Repository;
using Microsoft.Azure.Cosmos;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Orders API", Version = "v1" });
});

// Register Cosmos DB or In-Memory Repository
var useCosmosDb = builder.Configuration.GetValue<bool>("UseCosmosDb", false);

if (useCosmosDb)
{
    // Cosmos DB Repository
    var cosmosConfig = builder.Configuration.GetSection("CosmosDb");
    var connectionString = cosmosConfig["ConnectionString"]
        ?? throw new InvalidOperationException("Cosmos DB connection string is not configured");
    var databaseName = cosmosConfig["DatabaseName"] ?? "EventDrivenDb";
    var containerName = cosmosConfig["OrdersContainerName"] ?? "orders";

    builder.Services.AddSingleton<CosmosClient>(sp =>
    {
        var clientOptions = new CosmosClientOptions
        {
            SerializerOptions = new CosmosSerializationOptions
            {
                PropertyNamingPolicy = CosmosPropertyNamingPolicy.CamelCase
            }
        };
        return new CosmosClient(connectionString, clientOptions);
    });

    builder.Services.AddSingleton<IRepository<Order>>(sp =>
    {
        var cosmosClient = sp.GetRequiredService<CosmosClient>();
        var logger = sp.GetRequiredService<ILogger<CosmosDbRepository<Order>>>();
        
        // Ensure database and container exist
        var database = cosmosClient.CreateDatabaseIfNotExistsAsync(databaseName).GetAwaiter().GetResult();
        var container = database.Database.CreateContainerIfNotExistsAsync(
            containerName,
            "/id").GetAwaiter().GetResult();

        return new CosmosDbRepository<Order>(container.Container, logger);
    });
}
else
{
    // In-Memory Repository for development
    builder.Services.AddSingleton<IRepository<Order>, InMemoryRepository<Order>>();
}

// Register Event Bus
builder.Services.AddSingleton<IEventBus, InMemoryEventBus>();

// Register Event Handlers
builder.Services.AddSingleton<ProductEventHandler>();

builder.Services.AddScoped<IOrderService, OrderService>();

var app = builder.Build();

// Subscribe to Product events
var eventBus = app.Services.GetRequiredService<IEventBus>();
var productEventHandler = app.Services.GetRequiredService<ProductEventHandler>();

eventBus.Subscribe<ProductCreatedEvent>(productEventHandler.HandleProductCreated);
eventBus.Subscribe<ProductUpdatedEvent>(productEventHandler.HandleProductUpdated);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();