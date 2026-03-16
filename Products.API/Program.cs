using Products.API.Services;
using Products.API.Models;
using Shared.EventBus;
using Shared.Repository;
using Microsoft.Azure.Cosmos;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Products API", Version = "v1" });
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
    var containerName = cosmosConfig["ProductsContainerName"] ?? "products";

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

    builder.Services.AddSingleton<IRepository<Product>>(sp =>
    {
        var cosmosClient = sp.GetRequiredService<CosmosClient>();
        var logger = sp.GetRequiredService<ILogger<CosmosDbRepository<Product>>>();
        
        // Ensure database and container exist
        var database = cosmosClient.CreateDatabaseIfNotExistsAsync(databaseName).GetAwaiter().GetResult();
        var container = database.Database.CreateContainerIfNotExistsAsync(
            containerName,
            "/id").GetAwaiter().GetResult();

        return new CosmosDbRepository<Product>(container.Container, logger);
    });
}
else
{
    // In-Memory Repository for development
    builder.Services.AddSingleton<IRepository<Product>, InMemoryRepository<Product>>();
}

// Register Event Bus - Choose one based on environment
if (builder.Configuration.GetValue<bool>("UseAzureServiceBus", false))
{
    // Azure Service Bus for production
    var serviceBusConfig = builder.Configuration.GetSection("AzureServiceBus");
    var connectionString = serviceBusConfig["ConnectionString"] 
        ?? throw new InvalidOperationException("Azure Service Bus connection string is not configured");
    var topicName = serviceBusConfig["TopicName"] ?? "events-topic";
    
    builder.Services.AddSingleton<IEventBus>(sp =>
    {
        var logger = sp.GetRequiredService<ILogger<AzureServiceBusEventBus>>();
        return new AzureServiceBusEventBus(connectionString, topicName, logger);
    });
}
else
{
    // In-memory for development/testing
    builder.Services.AddSingleton<IEventBus, InMemoryEventBus>();
}

builder.Services.AddScoped<IProductService, ProductService>();

var app = builder.Build();

// Seed sample data if using in-memory and not Cosmos
if (!useCosmosDb)
{
    using var scope = app.Services.CreateScope();
    var productService = scope.ServiceProvider.GetRequiredService<IProductService>();
    
    try
    {
        await productService.CreateAsync(new Products.API.Models.CreateProductRequest
        {
            Name = "Laptop",
            Description = "High-performance laptop",
            Price = 999.99m,
            Stock = 50
        });

        await productService.CreateAsync(new Products.API.Models.CreateProductRequest
        {
            Name = "Mouse",
            Description = "Wireless mouse",
            Price = 29.99m,
            Stock = 200
        });
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex, "Failed to seed sample data");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();
