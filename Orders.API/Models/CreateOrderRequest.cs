using System.ComponentModel.DataAnnotations;

namespace Orders.API.Models;

public class CreateOrderRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}