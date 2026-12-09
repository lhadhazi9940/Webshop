using System.ComponentModel.DataAnnotations;

namespace Webshop.Models;

public class Order
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public OrderStatus Status { get; set; } = OrderStatus.New;

    public decimal TotalPrice { get; set; }

    [MaxLength(300)]
    public string ShippingAddress { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? CustomerName { get; set; }

    [MaxLength(256)]
    public string? ContactEmail { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [MaxLength(300)]
    public string? BillingAddress { get; set; }

    public ShippingMethod? ShippingMethod { get; set; }

    public PaymentMethod? PaymentMethod { get; set; }

    public decimal ShippingFee { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}
