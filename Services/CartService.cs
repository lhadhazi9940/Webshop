using Microsoft.EntityFrameworkCore;
using Webshop.Data;
using Webshop.Dtos;
using Webshop.Exceptions;
using Webshop.Models;

namespace Webshop.Services;

public interface ICartService
{
    Task<CartDto> GetAsync(string userId);
    Task<CartDto> AddItemAsync(string userId, AddCartItemRequest request);
    Task<CartDto> UpdateItemAsync(string userId, int productId, int quantity);
    Task<CartDto> RemoveItemAsync(string userId, int productId);
    Task ClearAsync(string userId);
}

public class CartService(AppDbContext db) : ICartService
{
    public async Task<CartDto> GetAsync(string userId)
    {
        var items = await db.CartItems
            .AsNoTracking()
            .Where(ci => ci.UserId == userId)
            .OrderBy(ci => ci.Id)
            .Select(ci => new CartItemDto(
                ci.ProductId,
                ci.Product.Name,
                ci.Product.ImageUrl,
                ci.Product.Price,
                ci.Quantity,
                ci.Product.Price * ci.Quantity))
            .ToListAsync();

        return new CartDto(items, items.Sum(i => i.LineTotal), items.Sum(i => i.Quantity));
    }

    public async Task<CartDto> AddItemAsync(string userId, AddCartItemRequest request)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive)
            ?? throw new NotFoundException($"A(z) {request.ProductId} azonosítójú termék nem található.");

        var cartItem = await db.CartItems
            .FirstOrDefaultAsync(ci => ci.UserId == userId && ci.ProductId == request.ProductId);

        if (cartItem is null)
        {
            cartItem = new CartItem { UserId = userId, ProductId = product.Id, Quantity = 0 };
            db.CartItems.Add(cartItem);
        }

        var newQuantity = cartItem.Quantity + request.Quantity;
        EnsureStock(product, newQuantity);
        cartItem.Quantity = newQuantity;

        await SaveChangesAsync();
        return await GetAsync(userId);
    }

    public async Task<CartDto> UpdateItemAsync(string userId, int productId, int quantity)
    {
        var cartItem = await FindItemAsync(userId, productId);

        EnsureStock(cartItem.Product, quantity);
        cartItem.Quantity = quantity;

        await SaveChangesAsync();
        return await GetAsync(userId);
    }

    public async Task<CartDto> RemoveItemAsync(string userId, int productId)
    {
        var cartItem = await FindItemAsync(userId, productId);

        db.CartItems.Remove(cartItem);
        await SaveChangesAsync();

        return await GetAsync(userId);
    }

    public async Task ClearAsync(string userId)
    {
        var cartItems = await db.CartItems.Where(ci => ci.UserId == userId).ToListAsync();

        db.CartItems.RemoveRange(cartItems);
        await SaveChangesAsync();
    }

    private async Task<CartItem> FindItemAsync(string userId, int productId) =>
        await db.CartItems
            .Include(ci => ci.Product)
            .FirstOrDefaultAsync(ci => ci.UserId == userId && ci.ProductId == productId)
        ?? throw new NotFoundException("Ez a termék nincs a kosárban.");

    private static void EnsureStock(Product product, int requestedQuantity)
    {
        if (requestedQuantity > product.Stock)
        {
            throw new BusinessRuleException(
                $"Nincs elég készlet a(z) \"{product.Name}\" termékből (elérhető: {product.Stock} db).");
        }
    }

    private async Task SaveChangesAsync()
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException("A kosár időközben megváltozott. Frissítsd az oldalt, és próbáld újra.");
        }
    }
}
