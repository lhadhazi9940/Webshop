using System.Net;
using Webshop.Dtos;
using Webshop.Models;

namespace Webshop.Tests;

public class CartAndOrderTests(WebshopApiFactory factory) : IClassFixture<WebshopApiFactory>
{
    [Fact]
    public async Task Cart_WithoutLogin_ReturnsUnauthorized()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/cart");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AddItem_SameProductTwice_QuantitiesAreAdded()
    {
        var product = await factory.CreateProductAsync(price: 1500, stock: 10);
        var customer = await factory.CreateNewCustomerClientAsync();

        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 2 });
        var response = await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 3 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cart = await response.ReadAsync<CartDto>();
        var item = Assert.Single(cart.Items);
        Assert.Equal(5, item.Quantity);
        Assert.Equal(7500m, cart.Total);
    }

    [Fact]
    public async Task AddItem_MoreThanStock_ReturnsBadRequest()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 2);
        var customer = await factory.CreateNewCustomerClientAsync();

        var response = await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 3 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RemoveItem_RemovesProductFromCart()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });

        var response = await customer.DeleteAsync($"/api/cart/items/{product.Id}");

        var cart = await response.ReadAsync<CartDto>();
        Assert.Empty(cart.Items);
    }

    [Fact]
    public async Task PlaceOrder_WithEmptyCart_ReturnsBadRequest()
    {
        var customer = await factory.CreateNewCustomerClientAsync();

        var response = await customer.PostJsonAsync("/api/orders", new PlaceOrderRequest { ShippingAddress = "1111 Budapest, Teszt u. 1." });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_CreatesOrder_DecreasesStock_AndEmptiesCart()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 10);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 3 });

        var orderResponse = await customer.PostJsonAsync("/api/orders", new PlaceOrderRequest { ShippingAddress = "1111 Budapest, Teszt u. 1." });

        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);
        var order = await orderResponse.ReadAsync<OrderDto>();
        Assert.Equal(OrderStatus.New, order.Status);
        Assert.Equal(6000m, order.TotalPrice);

        var productAfter = await (await customer.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>();
        Assert.Equal(7, productAfter.Stock);

        var cart = await (await customer.GetAsync("/api/cart")).ReadAsync<CartDto>();
        Assert.Empty(cart.Items);
    }

    [Fact]
    public async Task OrderPrice_DoesNotChange_WhenProductPriceChangesLater()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 10);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var order = await (await customer.PostJsonAsync("/api/orders", new PlaceOrderRequest { ShippingAddress = "Teszt cím" })).ReadAsync<OrderDto>();

        var admin = await factory.CreateAdminClientAsync();
        await admin.PutJsonAsync($"/api/products/{product.Id}", new ProductRequest
        {
            Name = product.Name,
            Description = product.Description,
            Price = 5000,
            Stock = product.Stock,
            CategoryId = product.CategoryId
        });

        var orderAfter = await (await customer.GetAsync($"/api/orders/{order.Id}")).ReadAsync<OrderDto>();
        Assert.Equal(1000m, orderAfter.TotalPrice);
    }

    [Fact]
    public async Task GetOrder_OfAnotherCustomer_ReturnsNotFound()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var owner = await factory.CreateNewCustomerClientAsync();
        await owner.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var order = await (await owner.PostJsonAsync("/api/orders", new PlaceOrderRequest { ShippingAddress = "Teszt cím" })).ReadAsync<OrderDto>();

        var otherCustomer = await factory.CreateNewCustomerClientAsync();
        var response = await otherCustomer.GetAsync($"/api/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CancelOrder_AsAdmin_RestoresStock()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 10);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 4 });
        var order = await (await customer.PostJsonAsync("/api/orders", new PlaceOrderRequest { ShippingAddress = "Teszt cím" })).ReadAsync<OrderDto>();

        var admin = await factory.CreateAdminClientAsync();
        var response = await admin.PutJsonAsync($"/api/orders/{order.Id}/status", new UpdateOrderStatusRequest { Status = OrderStatus.Cancelled });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var productAfter = await (await admin.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>();
        Assert.Equal(10, productAfter.Stock);
    }
}
