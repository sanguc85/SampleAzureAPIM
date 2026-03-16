using Shared.Events;
using Orders.API.Models;
using System.Collections.Concurrent;

namespace Orders.API.EventHandlers;

public class ProductEventHandler
{
    private readonly ConcurrentDictionary<int, ProductCache> _productCache = new();
    private readonly ILogger<ProductEventHandler> _logger;

    public ProductEventHandler(ILogger<ProductEventHandler> logger)
    {
        _logger = logger;
    }

    public Task HandleProductCreated(ProductCreatedEvent @event)
    {
        _logger.LogInformation("Handling ProductCreatedEvent for Product ID {ProductId}", @event.ProductId);

        _productCache[@event.ProductId] = new ProductCache
        {
            ProductId = @event.ProductId,
            Name = @event.Name,
            Price = @event.Price,
            Stock = @event.Stock
        };

        _logger.LogInformation("Product {ProductId} added to cache", @event.ProductId);
        return Task.CompletedTask;
    }

    public Task HandleProductUpdated(ProductUpdatedEvent @event)
    {
        _logger.LogInformation("Handling ProductUpdatedEvent for Product ID {ProductId}", @event.ProductId);

        if (_productCache.TryGetValue(@event.ProductId, out var product))
        {
            if (@event.Name != null)
                product.Name = @event.Name;
            if (@event.Price.HasValue)
                product.Price = @event.Price.Value;
            if (@event.Stock.HasValue)
                product.Stock = @event.Stock.Value;

            _logger.LogInformation("Product {ProductId} updated in cache", @event.ProductId);
        }
        else
        {
            _logger.LogWarning("Product {ProductId} not found in cache", @event.ProductId);
        }

        return Task.CompletedTask;
    }

    public ProductCache? GetProduct(int productId)
    {
        _productCache.TryGetValue(productId, out var product);
        return product;
    }
}
