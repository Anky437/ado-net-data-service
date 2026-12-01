using System.ComponentModel.DataAnnotations;

namespace AdoNetDataService.Models;

public sealed class CreateOrderRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string CustomerName { get; set; } = string.Empty;

    [Required]
    [MinLength(1, ErrorMessage = "An order must contain at least one item.")]
    public List<OrderItemRequest> Items { get; set; } = [];
}

public sealed class OrderItemRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 10000)]
    public int Quantity { get; set; }
}
