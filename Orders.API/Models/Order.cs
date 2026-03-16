using Newtonsoft.Json;

namespace Orders.API.Models;

public class Order
{
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    
    [JsonProperty("orderId")]
    public int OrderId { get; set; }
    
    [JsonProperty("productId")]
    public int ProductId { get; set; }
    
    [JsonProperty("productName")]
    public string ProductName { get; set; } = string.Empty;
    
    [JsonProperty("quantity")]
    public int Quantity { get; set; }
    
    [JsonProperty("totalPrice")]
    public decimal TotalPrice { get; set; }
    
    [JsonProperty("createdAt")]
    public DateTime CreatedAt { get; set; }
}