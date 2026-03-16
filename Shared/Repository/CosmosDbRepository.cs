using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging;

namespace Shared.Repository;

public class CosmosDbRepository<T> : IRepository<T> where T : class
{
    private readonly Container _container;
    private readonly ILogger<CosmosDbRepository<T>> _logger;
    private readonly string _partitionKeyPath;

    public CosmosDbRepository(
        Container container,
        ILogger<CosmosDbRepository<T>> logger,
        string partitionKeyPath = "/id")
    {
        _container = container;
        _logger = logger;
        _partitionKeyPath = partitionKeyPath;
    }

    public async Task<T?> GetByIdAsync(string id)
    {
        try
        {
            var response = await _container.ReadItemAsync<T>(
                id,
                new PartitionKey(id));
            
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogWarning("Item with ID {Id} not found", id);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving item with ID {Id}", id);
            throw;
        }
    }

    public async Task<IEnumerable<T>> GetAllAsync()
    {
        try
        {
            var query = _container.GetItemQueryIterator<T>();
            var results = new List<T>();

            while (query.HasMoreResults)
            {
                var response = await query.ReadNextAsync();
                results.AddRange(response);
            }

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving all items");
            throw;
        }
    }

    public async Task<T> CreateAsync(T entity)
    {
        try
        {
            var response = await _container.CreateItemAsync(entity);
            _logger.LogInformation("Created item with ID {Id}", response.Resource);
            return response.Resource;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating item");
            throw;
        }
    }

    public async Task<T?> UpdateAsync(string id, T entity)
    {
        try
        {
            var response = await _container.ReplaceItemAsync(
                entity,
                id,
                new PartitionKey(id));
            
            _logger.LogInformation("Updated item with ID {Id}", id);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogWarning("Item with ID {Id} not found for update", id);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating item with ID {Id}", id);
            throw;
        }
    }

    public async Task<bool> DeleteAsync(string id)
    {
        try
        {
            await _container.DeleteItemAsync<T>(
                id,
                new PartitionKey(id));
            
            _logger.LogInformation("Deleted item with ID {Id}", id);
            return true;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogWarning("Item with ID {Id} not found for deletion", id);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting item with ID {Id}", id);
            throw;
        }
    }
}
