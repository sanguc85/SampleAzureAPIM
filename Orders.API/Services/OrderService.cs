using Orders.API.Models;
using Orders.API.EventHandlers;
using Shared.EventBus;
using Shared.Events;
using Shared.Repository;

namespace Orders.API.Services;

public class OrderService : IOrderService
{
    private readonly IRepository<Order> _repository;
    private readonly ProductEventHandler _productCache;
    private readonly IEventBus _eventBus;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        IRepository<Order> repository,
        ProductEventHandler productCache,
        IEventBus eventBus,
        ILogger<OrderService> logger)
    {
        _repository = repository;
        _productCache = productCache;
        _eventBus = eventBus;
        _logger = logger;
    }

    public async Task<IEnumerable<Order>> GetAllAsync()
    {
        return await _repository.GetAllAsync();
    }

    public async Task<Order?> GetByIdAsync(int id)
    {
        var orders = await _repository.GetAllAsync();
        return orders.FirstOrDefault(o => o.OrderId == id);
    }

    public async Task<Order> CreateAsync(CreateOrderRequest request)
    {
        // Get product from local cache (populated by events)
        var product = _productCache.GetProduct(request.ProductId);

        if (product == null)
        {
            throw new InvalidOperationException($"Product with ID {request.ProductId} not found in cache");
        }

        if (product.Stock < request.Quantity)
        {
            throw new InvalidOperationException($"Insufficient stock for product {request.ProductId}. Available: {product.Stock}, Requested: {request.Quantity}");
        }

        var orders = await _repository.GetAllAsync();
        var maxId = orders.Any() ? orders.Max(o => o.OrderId) : 0;

        var order = new Order
        {
            Id = Guid.NewGuid().ToString(),
            OrderId = maxId + 1,
            ProductId = request.ProductId,
            ProductName = product.Name,
            Quantity = request.Quantity,
            TotalPrice = product.Price * request.Quantity,
            CreatedAt = DateTime.UtcNow
        };

        await _repository.CreateAsync(order);

        // Publish OrderCreatedEvent
        await _eventBus.PublishAsync(new OrderCreatedEvent
        {
            OrderId = order.OrderId,
            ProductId = order.ProductId,
            Quantity = order.Quantity,
            TotalPrice = order.TotalPrice
        });

        _logger.LogInformation("Created order {OrderId} for product {ProductId}", order.OrderId, order.ProductId);

        return order;
    }
}