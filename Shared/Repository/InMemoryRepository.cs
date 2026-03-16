using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Shared.Repository;

public class InMemoryRepository<T> : IRepository<T> where T : class
{
    private readonly ConcurrentDictionary<string, T> _storage = new();
    private readonly ILogger<InMemoryRepository<T>> _logger;

    public InMemoryRepository(ILogger<InMemoryRepository<T>> logger)
    {
        _logger = logger;
    }

    public Task<T?> GetByIdAsync(string id)
    {
        _storage.TryGetValue(id, out var entity);
        return Task.FromResult(entity);
    }

    public Task<IEnumerable<T>> GetAllAsync()
    {
        return Task.FromResult<IEnumerable<T>>(_storage.Values.ToList());
    }

    public Task<T> CreateAsync(T entity)
    {
        // Use reflection to get the Id property
        var idProperty = typeof(T).GetProperty("Id");
        if (idProperty == null)
            throw new InvalidOperationException($"Entity {typeof(T).Name} does not have an Id property");

        var id = idProperty.GetValue(entity)?.ToString();
        if (string.IsNullOrEmpty(id))
            throw new InvalidOperationException("Entity Id cannot be null or empty");

        _storage[id] = entity;
        _logger.LogInformation("Created entity with ID {Id}", id);
        return Task.FromResult(entity);
    }

    public Task<T?> UpdateAsync(string id, T entity)
    {
        if (!_storage.ContainsKey(id))
        {
            _logger.LogWarning("Entity with ID {Id} not found for update", id);
            return Task.FromResult<T?>(null);
        }

        _storage[id] = entity;
        _logger.LogInformation("Updated entity with ID {Id}", id);
        return Task.FromResult<T?>(entity);
    }

    public Task<bool> DeleteAsync(string id)
    {
        var removed = _storage.TryRemove(id, out _);
        if (removed)
            _logger.LogInformation("Deleted entity with ID {Id}", id);
        else
            _logger.LogWarning("Entity with ID {Id} not found for deletion", id);
        
        return Task.FromResult(removed);
    }
}
