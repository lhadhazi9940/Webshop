using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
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
    IReadOnlyList<OrderItemDto> Items,
    string? CustomerName,
    string? PhoneNumber,
    string? BillingAddress,
    ShippingMethod? ShippingMethod,
    PaymentMethod? PaymentMethod,
    decimal ShippingFee);

/// <summary>A kosár egy, a vevő által ellenőrzött tétele.</summary>
public sealed record CheckoutItemRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Required, MaxLength(150)]
    public string ProductName { get; init; } = string.Empty;

    [Range(1, 100000)]
    public int Quantity { get; init; }

    [Range(typeof(decimal), "1", "100000000")]
    public decimal UnitPrice { get; init; }
}

/// <summary>A rendeléshez szükséges adatok és a jóváhagyott kosár.</summary>
public sealed record PlaceOrderRequest : IValidatableObject
{
    [Required, MaxLength(100)]
    public string CustomerName { get; init; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string CustomerEmail { get; init; } = string.Empty;

    [Required, MaxLength(30)]
    [RegularExpression(CheckoutValidation.PhonePattern, ErrorMessage = CheckoutValidation.PhoneError)]
    public string PhoneNumber { get; init; } = string.Empty;

    [Required, MaxLength(300)]
    public string BillingAddress { get; init; } = string.Empty;

    [MaxLength(300)]
    public string? ShippingAddress { get; init; }

    [Required, EnumDataType(typeof(ShippingMethod))]
    public ShippingMethod? ShippingMethod { get; init; }

    [Required, EnumDataType(typeof(PaymentMethod))]
    public PaymentMethod? PaymentMethod { get; init; }

    [Required, MinLength(1)]
    public IReadOnlyList<CheckoutItemRequest> ExpectedItems { get; init; } = [];

    [Required, Range(typeof(decimal), "0", "100000000")]
    public decimal? ExpectedShippingFee { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(BillingAddress) && !CheckoutValidation.IsValidAddress(BillingAddress))
            yield return new ValidationResult("A számlázási cím 4 jegyű irányítószámmal kezdődjön, amelyet további címadatok követnek, például 1111 Budapest, Teszt utca 1.", [nameof(BillingAddress)]);

        if (ShippingMethod == Models.ShippingMethod.HomeDelivery && string.IsNullOrWhiteSpace(ShippingAddress))
            yield return new ValidationResult("Házhozszállításhoz szállítási cím szükséges.", [nameof(ShippingAddress)]);
        else if (ShippingMethod == Models.ShippingMethod.HomeDelivery &&
                 !CheckoutValidation.IsValidAddress(ShippingAddress!))
            yield return new ValidationResult("A szállítási cím 4 jegyű irányítószámmal kezdődjön, amelyet további címadatok követnek, például 1111 Budapest, Teszt utca 1.", [nameof(ShippingAddress)]);

        if ((ShippingMethod == Models.ShippingMethod.Pickup && PaymentMethod != Models.PaymentMethod.Cash) ||
            (ShippingMethod == Models.ShippingMethod.HomeDelivery && PaymentMethod != Models.PaymentMethod.CashOnDelivery))
            yield return new ValidationResult("A szállítási és fizetési mód nem használható együtt.", [nameof(PaymentMethod)]);
    }

}

public static class CheckoutValidation
{
    public const string PhonePattern = @"[ \t]*(?:\+36|06)[ -]?(?:[0-9][ -]?){7,8}[0-9][ \t]*";
    public const string PhoneError = "Adj meg egy magyar telefonszámot +36 vagy 06 előtaggal, például +36 30 123 4567.";

    public static bool IsValidAddress(string address) =>
        Regex.IsMatch(address.Trim(), @"\A[1-9][0-9]{3}[ ,]+(?=[^\r\n]*\p{L})[^\r\n]{3,}\z");
}

/// <summary>Az aktuálisan elérhető átvételi feltételek.</summary>
public sealed record CheckoutOptionsDto(decimal HomeDeliveryFee, string PickupLocation);

public class UpdateOrderStatusRequest
{
    [EnumDataType(typeof(OrderStatus))]
    public OrderStatus Status { get; set; }
}
