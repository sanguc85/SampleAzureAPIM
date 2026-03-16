using Products.API.Models;
using Shared.EventBus;
using Shared.Events;
using Shared.Repository;

namespace Products.API.Services;

public class ProductService : IProductService
{
    private readonly IRepository<Product> _repository;
    private readonly IEventBus _eventBus;
    private readonly ILogger<ProductService> _logger;
    private int _nextId = 1;

    public ProductService(
        IRepository<Product> repository,
        IEventBus eventBus,
        ILogger<ProductService> logger)
    {
        _repository = repository;
        _eventBus = eventBus;
        _logger = logger;
    }

    public async Task<IEnumerable<Product>> GetAllAsync()
    {
        return await _repository.GetAllAsync();
    }

    public async Task<Product?> GetByIdAsync(int id)
    {
        var products = await _repository.GetAllAsync();
        return products.FirstOrDefault(p => p.ProductId == id);
    }

    public async Task<Product> CreateAsync(CreateProductRequest request)
    {
        var products = await _repository.GetAllAsync();
        var maxId = products.Any() ? products.Max(p => p.ProductId) : 0;
        
        var product = new Product
        {
            Id = Guid.NewGuid().ToString(),
            ProductId = maxId + 1,
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            Stock = request.Stock,
            CreatedAt = DateTime.UtcNow
        };

        await _repository.CreateAsync(product);

        // Publish ProductCreatedEvent
        await _eventBus.PublishAsync(new ProductCreatedEvent
        {
            ProductId = product.ProductId,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            Stock = product.Stock
        });

        _logger.LogInformation("Created product {ProductId}: {ProductName}", product.ProductId, product.Name);

        return product;
    }

    public async Task<Product?> UpdateAsync(int id, UpdateProductRequest request)
    {
        var products = await _repository.GetAllAsync();
        var product = products.FirstOrDefault(p => p.ProductId == id);
        
        if (product == null)
            return null;

        if (request.Name != null)
            product.Name = request.Name;

        if (request.Description != null)
            product.Description = request.Description;

        if (request.Price.HasValue)
            product.Price = request.Price.Value;

        if (request.Stock.HasValue)
            product.Stock = request.Stock.Value;

        await _repository.UpdateAsync(product.Id, product);

        // Publish ProductUpdatedEvent
        await _eventBus.PublishAsync(new ProductUpdatedEvent
        {
            ProductId = product.ProductId,
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            Stock = request.Stock
        });

        _logger.LogInformation("Updated product {ProductId}: {ProductName}", product.ProductId, product.Name);

        return product;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var products = await _repository.GetAllAsync();
        var product = products.FirstOrDefault(p => p.ProductId == id);
        
        if (product == null)
            return false;

        var result = await _repository.DeleteAsync(product.Id);
        
        if (result)
            _logger.LogInformation("Deleted product {ProductId}", id);
        
        return result;
    }
}
