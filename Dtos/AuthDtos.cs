using System.ComponentModel.DataAnnotations;

namespace Webshop.Dtos;

public class RegisterRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8)]
    public string Password { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public record UserDto(string Id, string Email, string FullName, IReadOnlyList<string> Roles);

public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

/// <summary>A vásárló rendeléshez mentett profiladatai.</summary>
public sealed record ProfileDto(string FullName, string? PhoneNumber, string? BillingAddress, string? ShippingAddress);

/// <summary>A vásárló profiljának módosítása.</summary>
public sealed record UpdateProfileRequest : IValidatableObject
{
    [Required, MaxLength(100)]
    public string FullName { get; init; } = string.Empty;

    [MaxLength(30)]
    [RegularExpression(CheckoutValidation.PhonePattern, ErrorMessage = CheckoutValidation.PhoneError)]
    public string? PhoneNumber { get; init; }

    [MaxLength(300)]
    public string? BillingAddress { get; init; }

    [MaxLength(300)]
    public string? ShippingAddress { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(BillingAddress) && !CheckoutValidation.IsValidAddress(BillingAddress))
            yield return new ValidationResult("A számlázási cím 4 jegyű irányítószámmal kezdődjön, amelyet további címadatok követnek, például 1111 Budapest, Teszt utca 1.", [nameof(BillingAddress)]);
        if (!string.IsNullOrWhiteSpace(ShippingAddress) && !CheckoutValidation.IsValidAddress(ShippingAddress))
            yield return new ValidationResult("A szállítási cím 4 jegyű irányítószámmal kezdődjön, amelyet további címadatok követnek, például 1111 Budapest, Teszt utca 1.", [nameof(ShippingAddress)]);
    }
}
