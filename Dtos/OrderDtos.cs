using System.ComponentModel.DataAnnotations;
using Webshop.Models;

namespace Webshop.Dtos;

public record OrderItemDto(int ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

public record OrderDto(
    int Id,
    DateTime CreatedAt,
    OrderStatus Status,
    decimal TotalPrice,
    string ShippingAddress,
    string CustomerEmail,
    IReadOnlyList<OrderItemDto> Items);

public class PlaceOrderRequest
{
    [Required, MaxLength(300)]
    public string ShippingAddress { get; set; } = string.Empty;
}

public class UpdateOrderStatusRequest
{
    [EnumDataType(typeof(OrderStatus))]
    public OrderStatus Status { get; set; }
}
