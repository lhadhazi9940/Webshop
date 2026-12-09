using System.Data;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Webshop.Data;
using Webshop.Dtos;
using Webshop.Exceptions;
using Webshop.Models;

namespace Webshop.Services;

public interface IOrderService
{
    CheckoutOptionsDto GetCheckoutOptions();
    Task<OrderDto> PlaceOrderAsync(string userId, PlaceOrderRequest request);
    Task<IReadOnlyList<OrderDto>> GetForUserAsync(string userId);
    Task<OrderDto> GetByIdAsync(int orderId, string userId, bool isAdmin);
    Task<IReadOnlyList<OrderDto>> GetAllAsync();
    Task<OrderDto> UpdateStatusAsync(int orderId, OrderStatus newStatus);
}

public class OrderService(AppDbContext db) : IOrderService
{
    private const decimal HomeDeliveryFee = 1000m;
    private const string PickupLocation = "Egyeztetés alapján";

    private static readonly Expression<Func<Order, OrderDto>> ToDto = o => new OrderDto(
        o.Id,
        o.CreatedAt,
        o.Status,
        o.TotalPrice,
        o.ShippingAddress,
        o.ContactEmail ?? o.User.Email ?? string.Empty,
        o.Items
            .OrderBy(i => i.Id)
            .Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity, i.UnitPrice * i.Quantity))
            .ToList(),
        o.CustomerName,
        o.PhoneNumber,
        o.BillingAddress,
        o.ShippingMethod,
        o.PaymentMethod,
        o.ShippingFee);

    public CheckoutOptionsDto GetCheckoutOptions() => new(HomeDeliveryFee, PickupLocation);

    public async Task<OrderDto> PlaceOrderAsync(string userId, PlaceOrderRequest request)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;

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

        var shippingFee = request.ShippingMethod == ShippingMethod.HomeDelivery ? HomeDeliveryFee : 0m;
        if (request.ExpectedShippingFee != shippingFee ||
            cartItems.Count != request.ExpectedItems.Count ||
            cartItems.Any(ci => !request.ExpectedItems.Any(item =>
                item is not null &&
                item.ProductId == ci.ProductId &&
                item.Quantity == ci.Quantity &&
                item.UnitPrice == ci.Product.Price &&
                item.ProductName == ci.Product.Name)))
        {
            throw new BusinessRuleException("A kosár tartalma, az ár vagy a szállítási díj megváltozott. Frissítsd a kosarat, és ellenőrizd újra a rendelést.");
        }

        var order = new Order
        {
            UserId = userId,
            CustomerName = request.CustomerName.Trim(),
            ContactEmail = request.CustomerEmail.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            BillingAddress = request.BillingAddress.Trim(),
            ShippingAddress = request.ShippingMethod == ShippingMethod.HomeDelivery
                ? request.ShippingAddress!.Trim()
                : PickupLocation,
            ShippingMethod = request.ShippingMethod,
            PaymentMethod = request.PaymentMethod,
            ShippingFee = shippingFee,
            Items = cartItems.Select(ci => new OrderItem
            {
                ProductId = ci.ProductId,
                ProductName = ci.Product.Name,
                UnitPrice = ci.Product.Price,
                Quantity = ci.Quantity
            }).ToList()
        };
        order.TotalPrice = order.Items.Sum(i => i.UnitPrice * i.Quantity) + order.ShippingFee;

        foreach (var cartItem in cartItems)
        {
            cartItem.Product.Stock -= cartItem.Quantity;
        }

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId)
            ?? throw new NotFoundException("A felhasználó nem található.");
        user.FullName = order.CustomerName;
        if (user.PhoneNumber != order.PhoneNumber)
            user.PhoneNumberConfirmed = false;
        user.PhoneNumber = order.PhoneNumber;
        user.BillingAddress = order.BillingAddress;
        if (request.ShippingMethod == ShippingMethod.HomeDelivery)
            user.ShippingAddress = order.ShippingAddress;
        user.ConcurrencyStamp = Guid.NewGuid().ToString();

        db.Orders.Add(order);
        db.CartItems.RemoveRange(cartItems);
        await SaveChangesAsync();
        if (transaction is not null)
            await transaction.CommitAsync();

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
        await SaveChangesAsync();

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

    private async Task SaveChangesAsync()
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException("A készlet, a kosár vagy a profil időközben megváltozott. Frissítsd az oldalt, és próbáld újra.");
        }
    }
}
