using System.ComponentModel.DataAnnotations;

namespace Webshop.Dtos;

public record CartItemDto(
    int ProductId,
    string ProductName,
    string? ImageUrl,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal);

public record CartDto(IReadOnlyList<CartItemDto> Items, decimal Total, int ItemCount);

public class AddCartItemRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 100)]
    public int Quantity { get; set; } = 1;
}

public class UpdateCartItemRequest
{
    [Range(1, 100)]
    public int Quantity { get; set; }
}
