using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Webshop.Data;
using Webshop.Dtos;
using Webshop.Exceptions;
using Webshop.Models;

namespace Webshop.Services;

public interface IOrderService
{
    Task<OrderDto> PlaceOrderAsync(string userId, PlaceOrderRequest request);
    Task<IReadOnlyList<OrderDto>> GetForUserAsync(string userId);
    Task<OrderDto> GetByIdAsync(int orderId, string userId, bool isAdmin);
    Task<IReadOnlyList<OrderDto>> GetAllAsync();
    Task<OrderDto> UpdateStatusAsync(int orderId, OrderStatus newStatus);
}

public class OrderService(AppDbContext db) : IOrderService
{
    private static readonly Expression<Func<Order, OrderDto>> ToDto = o => new OrderDto(
        o.Id,
        o.CreatedAt,
        o.Status,
        o.TotalPrice,
        o.ShippingAddress,
        o.User.Email ?? string.Empty,
        o.Items
            .OrderBy(i => i.Id)
            .Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity, i.UnitPrice * i.Quantity))
            .ToList());

    public async Task<OrderDto> PlaceOrderAsync(string userId, PlaceOrderRequest request)
    {
        var cartItems = await db.CartItems
            .Include(ci => ci.Product)
            .Where(ci => ci.UserId == userId)
            .ToListAsync();

        if (cartItems.Count == 0)
        {
            throw new BusinessRuleException("A kosár üres, nincs mit megrendelni.");
        }

        foreach (var cartItem in cartItems)
        {
            EnsureCanBeOrdered(cartItem);
        }

        var order = new Order
        {
            UserId = userId,
            ShippingAddress = request.ShippingAddress.Trim(),
            Items = cartItems.Select(ci => new OrderItem
            {
                ProductId = ci.ProductId,
                ProductName = ci.Product.Name,
                UnitPrice = ci.Product.Price,
                Quantity = ci.Quantity
            }).ToList()
        };
        order.TotalPrice = order.Items.Sum(i => i.UnitPrice * i.Quantity);

        foreach (var cartItem in cartItems)
        {
            cartItem.Product.Stock -= cartItem.Quantity;
        }

        db.Orders.Add(order);
        db.CartItems.RemoveRange(cartItems);
        await db.SaveChangesAsync();

        return await GetByIdAsync(order.Id, userId, isAdmin: false);
    }

    public async Task<IReadOnlyList<OrderDto>> GetForUserAsync(string userId) =>
        await db.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(ToDto)
            .ToListAsync();

    public async Task<OrderDto> GetByIdAsync(int orderId, string userId, bool isAdmin) =>
        await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId && (isAdmin || o.UserId == userId))
            .Select(ToDto)
            .FirstOrDefaultAsync()
        ?? throw new NotFoundException($"A(z) {orderId} azonosítójú rendelés nem található.");

    public async Task<IReadOnlyList<OrderDto>> GetAllAsync() =>
        await db.Orders
            .AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .Select(ToDto)
            .ToListAsync();

    public async Task<OrderDto> UpdateStatusAsync(int orderId, OrderStatus newStatus)
    {
        var order = await db.Orders
            .Include(o => o.Items)
            .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId)
            ?? throw new NotFoundException($"A(z) {orderId} azonosítójú rendelés nem található.");

        if (order.Status == OrderStatus.Cancelled)
        {
            throw new BusinessRuleException("Törölt rendelés állapota már nem módosítható.");
        }

        if (newStatus == OrderStatus.Cancelled)
        {
            foreach (var item in order.Items)
            {
                item.Product.Stock += item.Quantity;
            }
        }

        order.Status = newStatus;
        await db.SaveChangesAsync();

        return await GetByIdAsync(orderId, order.UserId, isAdmin: true);
    }

    private static void EnsureCanBeOrdered(CartItem cartItem)
    {
        if (!cartItem.Product.IsActive)
        {
            throw new BusinessRuleException($"A(z) \"{cartItem.Product.Name}\" termék már nem rendelhető.");
        }

        if (cartItem.Quantity > cartItem.Product.Stock)
        {
            throw new BusinessRuleException(
                $"Nincs elég készlet a(z) \"{cartItem.Product.Name}\" termékből (elérhető: {cartItem.Product.Stock} db).");
        }
    }
}
