using System.Net;
using Microsoft.AspNetCore.Mvc;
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

        var response = await customer.PostJsonAsync("/api/orders", NewOrderRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_CreatesOrder_DecreasesStock_AndEmptiesCart()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 10);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 3 });

        var orderResponse = await customer.PostJsonAsync("/api/orders", NewOrderRequest(product, 3));

        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);
        var order = await orderResponse.ReadAsync<OrderDto>();
        Assert.Equal(OrderStatus.New, order.Status);
        Assert.Equal(6000m, order.TotalPrice);
        Assert.Equal(0m, order.ShippingFee);
        Assert.Equal(ShippingMethod.Pickup, order.ShippingMethod);
        Assert.Equal(PaymentMethod.Cash, order.PaymentMethod);
        Assert.Equal("Egyeztetés alapján", order.ShippingAddress);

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
        var order = await (await customer.PostJsonAsync("/api/orders", NewOrderRequest(product))).ReadAsync<OrderDto>();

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
        var order = await (await owner.PostJsonAsync("/api/orders", NewOrderRequest(product))).ReadAsync<OrderDto>();

        var otherCustomer = await factory.CreateNewCustomerClientAsync();
        var response = await otherCustomer.GetAsync($"/api/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetMyOrders_OnlyReturnsCurrentCustomersOrders()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var owner = await factory.CreateNewCustomerClientAsync();
        var otherCustomer = await factory.CreateNewCustomerClientAsync();
        await owner.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var order = await (await owner.PostJsonAsync("/api/orders", NewOrderRequest(product))).ReadAsync<OrderDto>();

        var ownersOrders = await (await owner.GetAsync("/api/orders")).ReadAsync<List<OrderDto>>();
        var othersOrders = await (await otherCustomer.GetAsync("/api/orders")).ReadAsync<List<OrderDto>>();

        Assert.Equal(order.Id, Assert.Single(ownersOrders).Id);
        Assert.Empty(othersOrders);
    }

    [Fact]
    public async Task CancelOrder_AsAdmin_RestoresStock()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 10);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 4 });
        var order = await (await customer.PostJsonAsync("/api/orders", NewOrderRequest(product, 4))).ReadAsync<OrderDto>();

        var admin = await factory.CreateAdminClientAsync();
        var response = await admin.PutJsonAsync($"/api/orders/{order.Id}/status", new UpdateOrderStatusRequest { Status = OrderStatus.Cancelled });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var productAfter = await (await admin.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>();
        Assert.Equal(10, productAfter.Stock);
    }

    [Fact]
    public async Task AdminOrders_CanListAndUpdateStatus_ButCustomerIsForbidden()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var order = await (await customer.PostJsonAsync("/api/orders", NewOrderRequest(product))).ReadAsync<OrderDto>();
        var status = new UpdateOrderStatusRequest { Status = OrderStatus.Processing };
        var admin = await factory.CreateAdminClientAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/orders/all")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PutJsonAsync($"/api/orders/{order.Id}/status", status)).StatusCode);
        var all = await (await admin.GetAsync("/api/orders/all")).ReadAsync<List<OrderDto>>();
        Assert.Contains(all, saved => saved.Id == order.Id);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutJsonAsync($"/api/orders/{order.Id}/status", status)).StatusCode);
        var updated = await (await customer.GetAsync($"/api/orders/{order.Id}")).ReadAsync<OrderDto>();
        Assert.Equal(OrderStatus.Processing, updated.Status);
    }

    [Fact]
    public async Task PlaceOrder_HomeDelivery_SavesDetailsAndShippingFee()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 2 });
        var request = NewOrderRequest(product, 2) with
        {
            ShippingMethod = ShippingMethod.HomeDelivery,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            ShippingAddress = "1111 Budapest, Szállítási u. 1.",
            BillingAddress = "2222 Budapest, Számlázási u. 2.",
            ExpectedShippingFee = 1000m
        };

        var response = await customer.PostJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsync<OrderDto>();
        var saved = await (await customer.GetAsync($"/api/orders/{created.Id}")).ReadAsync<OrderDto>();
        Assert.Equal(5000m, saved.TotalPrice);
        Assert.Equal(1000m, saved.ShippingFee);
        Assert.Equal(request.ShippingAddress, saved.ShippingAddress);
        Assert.Equal(request.BillingAddress, saved.BillingAddress);
        Assert.Equal(request.CustomerName, saved.CustomerName);
        Assert.Equal(request.CustomerEmail, saved.CustomerEmail);
        Assert.Equal(request.PhoneNumber, saved.PhoneNumber);
        Assert.Equal(ShippingMethod.HomeDelivery, saved.ShippingMethod);
        Assert.Equal(PaymentMethod.CashOnDelivery, saved.PaymentMethod);
    }

    [Fact]
    public async Task PlaceOrder_UpdatesProfile_PickupKeepsShippingAddress_AndRejectedOrderDoesNotChangeProfile()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        var firstRequest = NewOrderRequest(product) with
        {
            CustomerName = "Első Név",
            ShippingMethod = ShippingMethod.HomeDelivery,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            ShippingAddress = "7621 Pécs, Első utca 1.",
            BillingAddress = "1111 Budapest, Számla utca 2.",
            ExpectedShippingFee = 1000m
        };
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var firstResponse = await customer.PostJsonAsync("/api/orders", firstRequest);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var firstOrder = await firstResponse.ReadAsync<OrderDto>();
        var firstProfile = await (await customer.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>();
        Assert.Equal(firstRequest.CustomerName, firstProfile.FullName);
        Assert.Equal(firstRequest.PhoneNumber, firstProfile.PhoneNumber);
        Assert.Equal(firstRequest.BillingAddress, firstProfile.BillingAddress);
        Assert.Equal(firstRequest.ShippingAddress, firstProfile.ShippingAddress);

        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var rejected = await customer.PostJsonAsync("/api/orders", NewOrderRequest(product) with
        {
            CustomerName = "Nem mentett Név",
            ExpectedShippingFee = 1m
        });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal(firstProfile, await (await customer.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>());

        var pickup = NewOrderRequest(product) with { CustomerName = "Második Név", BillingAddress = "2222 Budapest, Második utca 3." };
        Assert.Equal(HttpStatusCode.Created, (await customer.PostJsonAsync("/api/orders", pickup)).StatusCode);
        var updatedProfile = await (await customer.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>();
        Assert.Equal(pickup.CustomerName, updatedProfile.FullName);
        Assert.Equal(pickup.BillingAddress, updatedProfile.BillingAddress);
        Assert.Equal(firstRequest.ShippingAddress, updatedProfile.ShippingAddress);
        var savedFirstOrder = await (await customer.GetAsync($"/api/orders/{firstOrder.Id}")).ReadAsync<OrderDto>();
        Assert.Equal(firstRequest.CustomerName, savedFirstOrder.CustomerName);
        Assert.Equal(firstRequest.BillingAddress, savedFirstOrder.BillingAddress);
    }

    [Fact]
    public async Task PlaceOrder_InvalidPaymentCombinationOrMissingDeliveryAddress_ReturnsBadRequest()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var request = NewOrderRequest(product);

        var wrongPayment = await customer.PostJsonAsync("/api/orders", request with { PaymentMethod = PaymentMethod.CashOnDelivery });
        var missingAddress = await customer.PostJsonAsync("/api/orders", request with
        {
            ShippingMethod = ShippingMethod.HomeDelivery,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            ExpectedShippingFee = 1000m
        });

        Assert.Equal(HttpStatusCode.BadRequest, wrongPayment.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingAddress.StatusCode);
        Assert.Single((await (await customer.GetAsync("/api/cart")).ReadAsync<CartDto>()).Items);
    }

    [Theory]
    [InlineData("+36 30 123 4567", "1111 Budapest, Teszt utca 1.")]
    [InlineData("06-1-234-5678", "7621 Pécs")]
    [InlineData("+3612345678", "1111, Budapest")]
    [InlineData("06301234567", " 1111 Budapest, Fő tér 4/A ")]
    public async Task PlaceOrder_ValidPhoneAndDeliveryAddress_IsAccepted(string phone, string address)
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var request = NewOrderRequest(product) with
        {
            PhoneNumber = phone,
            ShippingMethod = ShippingMethod.HomeDelivery,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            ShippingAddress = address,
            BillingAddress = "2222 Budapest, Számlázási u. 2.",
            ExpectedShippingFee = 1000m
        };

        var response = await customer.PostJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.ReadAsync<OrderDto>();
        Assert.Equal(address.Trim(), order.ShippingAddress);
        Assert.Equal(request.BillingAddress, order.BillingAddress);
    }

    [Theory]
    [InlineData("231231", ShippingMethod.Pickup)]
    [InlineData("Budapest, Teszt utca 1.", ShippingMethod.Pickup)]
    [InlineData("0000 Budapest", ShippingMethod.Pickup)]
    [InlineData("1111 123", ShippingMethod.Pickup)]
    [InlineData("1111 A", ShippingMethod.Pickup)]
    [InlineData("231231", ShippingMethod.HomeDelivery)]
    public async Task PlaceOrder_InvalidBillingAddress_RejectsWithoutChangingCartOrStock(
        string billingAddress, ShippingMethod shippingMethod)
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var request = NewOrderRequest(product) with
        {
            BillingAddress = billingAddress,
            ShippingMethod = shippingMethod,
            PaymentMethod = shippingMethod == ShippingMethod.HomeDelivery ? PaymentMethod.CashOnDelivery : PaymentMethod.Cash,
            ShippingAddress = shippingMethod == ShippingMethod.HomeDelivery ? "1111 Budapest, Teszt utca 1." : null,
            ExpectedShippingFee = shippingMethod == ShippingMethod.HomeDelivery ? 1000m : 0m
        };

        var response = await customer.PostJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadAsync<ValidationProblemDetails>();
        Assert.Contains(nameof(PlaceOrderRequest.BillingAddress), errors.Errors.Keys);
        Assert.Single((await (await customer.GetAsync("/api/cart")).ReadAsync<CartDto>()).Items);
        Assert.Empty(await (await customer.GetAsync("/api/orders")).ReadAsync<List<OrderDto>>());
        Assert.Equal(5, (await (await customer.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>()).Stock);
    }

    [Fact]
    public async Task PlaceOrder_BillingAddressSameAsDelivery_IsAccepted()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var request = NewOrderRequest(product) with
        {
            ShippingMethod = ShippingMethod.HomeDelivery,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            ShippingAddress = "7621 Pécs",
            BillingAddress = "7621 Pécs",
            ExpectedShippingFee = 1000m
        };

        var response = await customer.PostJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.ReadAsync<OrderDto>();
        Assert.Equal(request.ShippingAddress, order.BillingAddress);
    }

    [Theory]
    [InlineData("123456789", "1111 Budapest", "PhoneNumber")]
    [InlineData("+44 20 1234 5678", "1111 Budapest", "PhoneNumber")]
    [InlineData("+36 30 123", "1111 Budapest", "PhoneNumber")]
    [InlineData("06 30 123 45678", "1111 Budapest", "PhoneNumber")]
    [InlineData("+36 30 123 4567", "Budapest, Teszt utca 1.", "ShippingAddress")]
    [InlineData("+36 30 123 4567", "12345 Budapest", "ShippingAddress")]
    [InlineData("+36 30 123 4567", "0000 Budapest", "ShippingAddress")]
    [InlineData("+36 30 123 4567", "1111 123", "ShippingAddress")]
    [InlineData("+36 30 123 4567", "1111 A", "ShippingAddress")]
    public async Task PlaceOrder_InvalidPhoneOrDeliveryAddress_RejectsWithoutChangingCartOrStock(
        string phone, string address, string invalidField)
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var request = NewOrderRequest(product) with
        {
            PhoneNumber = phone,
            ShippingMethod = ShippingMethod.HomeDelivery,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            ShippingAddress = address,
            ExpectedShippingFee = 1000m
        };

        var response = await customer.PostJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadAsync<ValidationProblemDetails>();
        Assert.Contains(invalidField, errors.Errors.Keys);
        Assert.Single((await (await customer.GetAsync("/api/cart")).ReadAsync<CartDto>()).Items);
        Assert.Empty(await (await customer.GetAsync("/api/orders")).ReadAsync<List<OrderDto>>());
        Assert.Equal(5, (await (await customer.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>()).Stock);
    }

    [Fact]
    public async Task PlaceOrder_MissingCustomerDetailsOrPayment_ReturnsBadRequest()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var request = NewOrderRequest(product);

        var missingName = await customer.PostJsonAsync("/api/orders", request with { CustomerName = " " });
        var invalidEmail = await customer.PostJsonAsync("/api/orders", request with { CustomerEmail = "nem-email" });
        var missingPhone = await customer.PostJsonAsync("/api/orders", request with { PhoneNumber = "" });
        var missingBilling = await customer.PostJsonAsync("/api/orders", request with { BillingAddress = "" });
        var missingPayment = await customer.PostJsonAsync("/api/orders", request with { PaymentMethod = null });

        Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingPhone.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingBilling.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingPayment.StatusCode);
        Assert.Single((await (await customer.GetAsync("/api/cart")).ReadAsync<CartDto>()).Items);
    }

    [Fact]
    public async Task PlaceOrder_ChangedCartOrShippingFee_RejectsWithoutClearingCart()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 2 });
        var request = NewOrderRequest(product);

        var changedQuantity = await customer.PostJsonAsync("/api/orders", request);
        var changedFee = await customer.PostJsonAsync("/api/orders", NewOrderRequest(product, 2) with { ExpectedShippingFee = 1m });

        Assert.Equal(HttpStatusCode.BadRequest, changedQuantity.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, changedFee.StatusCode);
        var cart = await (await customer.GetAsync("/api/cart")).ReadAsync<CartDto>();
        Assert.Equal(2, Assert.Single(cart.Items).Quantity);
        Assert.Equal(5, (await (await customer.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>()).Stock);
    }

    [Fact]
    public async Task PlaceOrder_PriceChangedAfterReview_RejectsWithoutClearingCart()
    {
        var product = await factory.CreateProductAsync(price: 2000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();
        await customer.PostJsonAsync("/api/cart/items", new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var admin = await factory.CreateAdminClientAsync();
        var update = await admin.PutJsonAsync($"/api/products/{product.Id}", new ProductRequest
        {
            Name = product.Name,
            Description = product.Description,
            Price = 3000,
            Stock = product.Stock,
            CategoryId = product.CategoryId
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var response = await customer.PostJsonAsync("/api/orders", NewOrderRequest(product));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var cart = await (await customer.GetAsync("/api/cart")).ReadAsync<CartDto>();
        Assert.Equal(3000m, Assert.Single(cart.Items).UnitPrice);
        Assert.Empty(await (await customer.GetAsync("/api/orders")).ReadAsync<List<OrderDto>>());
    }

    [Fact]
    public async Task CheckoutOptions_RequiresLogin_AndReturnsCurrentFee()
    {
        var guest = factory.CreateClient();
        var customer = await factory.CreateNewCustomerClientAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/orders/checkout-options")).StatusCode);
        var response = await customer.GetAsync("/api/orders/checkout-options");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var options = await response.ReadAsync<CheckoutOptionsDto>();
        Assert.Equal(1000m, options.HomeDeliveryFee);
        Assert.Equal("Egyeztetés alapján", options.PickupLocation);
    }

    private static PlaceOrderRequest NewOrderRequest(ProductDto? product = null, int quantity = 1) => new()
    {
        CustomerName = "Teszt Vásárló",
        CustomerEmail = "teszt@example.com",
        PhoneNumber = "+36 30 123 4567",
        BillingAddress = "1111 Budapest, Teszt u. 1.",
        ShippingMethod = ShippingMethod.Pickup,
        PaymentMethod = PaymentMethod.Cash,
        ExpectedShippingFee = 0m,
        ExpectedItems =
        [
            new CheckoutItemRequest
            {
                ProductId = product?.Id ?? 1,
                ProductName = product?.Name ?? "Teszt",
                UnitPrice = product?.Price ?? 1000m,
                Quantity = quantity
            }
        ]
    };
}
