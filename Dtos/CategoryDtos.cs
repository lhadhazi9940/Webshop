using System.ComponentModel.DataAnnotations;

namespace Webshop.Dtos;

public record CategoryDto(int Id, string Name, string? Description, int ProductCount);

public class CategoryRequest
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }
}
