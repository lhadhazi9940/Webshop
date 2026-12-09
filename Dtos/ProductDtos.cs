using System.ComponentModel.DataAnnotations;

namespace Webshop.Dtos;

public record ProductDto(
    int Id,
    string Name,
    string Description,
    decimal Price,
    int Stock,
    string? ImageUrl,
    int CategoryId,
    string CategoryName);

public class ProductRequest
{
    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Range(typeof(decimal), "1", "100000000")]
    public decimal Price { get; set; }

    [Range(0, 100000)]
    public int Stock { get; set; }

    [Range(0, 100000)]
    public int? ExpectedStock { get; set; }

    [MaxLength(500)]
    public string? ImageUrl { get; set; }

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }
}

public class ProductQuery
{
    public string? Search { get; set; }

    public int? CategoryId { get; set; }

    public decimal? MinPrice { get; set; }

    public decimal? MaxPrice { get; set; }

    public bool InStock { get; set; }

    [EnumDataType(typeof(ProductSort))]
    public ProductSort Sort { get; set; } = ProductSort.NameAscending;
}

public enum ProductSort
{
    NameAscending,
    NameDescending,
    PriceAscending,
    PriceDescending
}
