using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Webshop.Data;
using Webshop.Dtos;
using Webshop.Exceptions;
using Webshop.Models;

namespace Webshop.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync();
    Task<CategoryDto> GetByIdAsync(int id);
    Task<CategoryDto> CreateAsync(CategoryRequest request);
    Task<CategoryDto> UpdateAsync(int id, CategoryRequest request);
    Task DeleteAsync(int id);
}

public class CategoryService(AppDbContext db) : ICategoryService
{
    private static readonly Expression<Func<Category, CategoryDto>> ToDto = c =>
        new CategoryDto(c.Id, c.Name, c.Description, c.Products.Count(p => p.IsActive));

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync() =>
        await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(ToDto)
            .ToListAsync();

    public async Task<CategoryDto> GetByIdAsync(int id) =>
        await db.Categories
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync()
        ?? throw new NotFoundException($"A(z) {id} azonosítójú kategória nem található.");

    public async Task<CategoryDto> CreateAsync(CategoryRequest request)
    {
        await EnsureNameIsUniqueAsync(request.Name);

        var category = new Category();
        Apply(category, request);

        db.Categories.Add(category);
        await db.SaveChangesAsync();

        return await GetByIdAsync(category.Id);
    }

    public async Task<CategoryDto> UpdateAsync(int id, CategoryRequest request)
    {
        var category = await FindAsync(id);
        await EnsureNameIsUniqueAsync(request.Name, exceptId: id);

        Apply(category, request);
        await db.SaveChangesAsync();

        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var category = await FindAsync(id);

        if (await db.Products.AnyAsync(p => p.CategoryId == id))
        {
            throw new BusinessRuleException("A kategória nem törölhető, mert tartoznak hozzá termékek.");
        }

        db.Categories.Remove(category);
        await db.SaveChangesAsync();
    }

    private async Task<Category> FindAsync(int id) =>
        await db.Categories.FindAsync(id)
        ?? throw new NotFoundException($"A(z) {id} azonosítójú kategória nem található.");

    private async Task EnsureNameIsUniqueAsync(string name, int? exceptId = null)
    {
        var normalizedName = name.Trim().ToLower();
        var exists = await db.Categories.AnyAsync(c => c.Name.ToLower() == normalizedName && c.Id != exceptId);

        if (exists)
        {
            throw new BusinessRuleException($"Már létezik \"{name.Trim()}\" nevű kategória.");
        }
    }

    private static void Apply(Category category, CategoryRequest request)
    {
        category.Name = request.Name.Trim();
        category.Description = request.Description?.Trim();
    }
}
