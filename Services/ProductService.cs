using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Webshop.Data;
using Webshop.Dtos;
using Webshop.Exceptions;
using Webshop.Models;

namespace Webshop.Services;

public interface IProductService
{
    Task<IReadOnlyList<ProductDto>> GetAllAsync(ProductQuery query);
    Task<ProductDto> GetByIdAsync(int id);
    Task<ProductDto> CreateAsync(ProductRequest request);
    Task<ProductDto> UpdateAsync(int id, ProductRequest request);
    Task DeleteAsync(int id);
}

public class ProductService(AppDbContext db) : IProductService
{
    private static readonly Expression<Func<Product, ProductDto>> ToDto = p => new ProductDto(
        p.Id, p.Name, p.Description, p.Price, p.Stock, p.ImageUrl, p.CategoryId, p.Category.Name);

    public async Task<IReadOnlyList<ProductDto>> GetAllAsync(ProductQuery query)
    {
        var products = db.Products.AsNoTracking().Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            products = products.Where(p => p.Name.Contains(term) || p.Description.Contains(term));
        }

        if (query.CategoryId is not null)
        {
            products = products.Where(p => p.CategoryId == query.CategoryId);
        }

        if (query.MinPrice is not null)
        {
            products = products.Where(p => p.Price >= query.MinPrice);
        }

        if (query.MaxPrice is not null)
        {
            products = products.Where(p => p.Price <= query.MaxPrice);
        }

        if (query.InStock)
        {
            products = products.Where(p => p.Stock > 0);
        }

        var sorted = query.Sort switch
        {
            ProductSort.NameDescending => products.OrderByDescending(p => p.Name).ThenBy(p => p.Id),
            ProductSort.PriceAscending => products.OrderBy(p => p.Price).ThenBy(p => p.Name).ThenBy(p => p.Id),
            ProductSort.PriceDescending => products.OrderByDescending(p => p.Price).ThenBy(p => p.Name).ThenBy(p => p.Id),
            ProductSort.NameAscending => products.OrderBy(p => p.Name).ThenBy(p => p.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(query.Sort))
        };

        return await sorted
            .Select(ToDto)
            .ToListAsync();
    }

    public async Task<ProductDto> GetByIdAsync(int id) =>
        await db.Products
            .AsNoTracking()
            .Where(p => p.Id == id && p.IsActive)
            .Select(ToDto)
            .FirstOrDefaultAsync()
        ?? throw new NotFoundException($"A(z) {id} azonosítójú termék nem található.");

    public async Task<ProductDto> CreateAsync(ProductRequest request)
    {
        await EnsureCategoryExistsAsync(request.CategoryId);

        var product = new Product();
        Apply(product, request);

        db.Products.Add(product);
        await SaveChangesAsync();

        return await GetByIdAsync(product.Id);
    }

    public async Task<ProductDto> UpdateAsync(int id, ProductRequest request)
    {
        var product = await FindActiveAsync(id);
        await EnsureCategoryExistsAsync(request.CategoryId);
        if (request.ExpectedStock is not null && request.ExpectedStock != product.Stock)
        {
            throw new BusinessRuleException("A készlet időközben megváltozott. Frissítsd az adatokat, válaszd ki újra a terméket, és ellenőrizd a módosítást.");
        }

        Apply(product, request);
        await SaveChangesAsync();

        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var product = await FindActiveAsync(id);
        product.IsActive = false;

        var cartItems = await db.CartItems.Where(ci => ci.ProductId == id).ToListAsync();
        db.CartItems.RemoveRange(cartItems);

        await SaveChangesAsync();
    }

    private async Task<Product> FindActiveAsync(int id) =>
        await db.Products.FirstOrDefaultAsync(p => p.Id == id && p.IsActive)
        ?? throw new NotFoundException($"A(z) {id} azonosítójú termék nem található.");

    private async Task EnsureCategoryExistsAsync(int categoryId)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == categoryId))
        {
            throw new BusinessRuleException($"A(z) {categoryId} azonosítójú kategória nem létezik.");
        }
    }

    private static void Apply(Product product, ProductRequest request)
    {
        product.Name = request.Name.Trim();
        product.Description = request.Description?.Trim() ?? string.Empty;
        product.Price = request.Price;
        product.Stock = request.Stock;
        product.ImageUrl = string.IsNullOrWhiteSpace(request.ImageUrl) ? null : request.ImageUrl.Trim();
        product.CategoryId = request.CategoryId;
    }

    private async Task SaveChangesAsync()
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException("A termék vagy a kosár időközben megváltozott. Frissítsd az oldalt, és próbáld újra.");
        }
    }
}
