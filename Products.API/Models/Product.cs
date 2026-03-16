using Newtonsoft.Json;

namespace Products.API.Models;

public class Product
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    
    [JsonProperty("productId")]
    public int ProductId { get; set; }
    
    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;
    
    [JsonProperty("description")]
    public string Description { get; set; } = string.Empty;
    
    [JsonProperty("price")]
    public decimal Price { get; set; }
    
    [JsonProperty("stock")]
    public int Stock { get; set; }
    
    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; }
}
