using System.Net;
using Webshop.Data;
using Webshop.Dtos;

namespace Webshop.Tests;

public class ProductsTests(WebshopApiFactory factory) : IClassFixture<WebshopApiFactory>
{
    [Fact]
    public async Task GetAll_WithoutLogin_ReturnsSeededProducts()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var products = await response.ReadAsync<List<ProductDto>>();
        Assert.NotEmpty(products);
    }

    [Fact]
    public async Task GetAll_WithMaxPrice_ReturnsOnlyCheaperProducts()
    {
        var client = factory.CreateClient();

        var products = await (await client.GetAsync("/api/products?maxPrice=10000")).ReadAsync<List<ProductDto>>();

        Assert.NotEmpty(products);
        Assert.All(products, p => Assert.True(p.Price <= 10000));
    }

    [Fact]
    public async Task GetById_UnknownId_ReturnsNotFound()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutLogin_ReturnsUnauthorized()
    {
        var client = factory.CreateClient();

        var response = await client.PostJsonAsync("/api/products", ValidProduct());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsCustomer_ReturnsForbidden()
    {
        var client = await factory.CreateLoggedInClientAsync(DbSeeder.CustomerEmail, DbSeeder.CustomerPassword);

        var response = await client.PostJsonAsync("/api/products", ValidProduct());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsAdmin_ReturnsCreatedProduct()
    {
        var admin = await factory.CreateAdminClientAsync();

        var response = await admin.PostJsonAsync("/api/products", ValidProduct());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await response.ReadAsync<ProductDto>();
        Assert.Equal("Admin által felvitt termék", product.Name);
        Assert.Equal(1990m, product.Price);
    }

    [Fact]
    public async Task Create_WithNegativePrice_ReturnsBadRequest()
    {
        var admin = await factory.CreateAdminClientAsync();
        var request = ValidProduct();
        request.Price = -5;

        var response = await admin.PostJsonAsync("/api/products", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_AsAdmin_ProductDisappearsFromShop()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var admin = await factory.CreateAdminClientAsync();

        var deleteResponse = await admin.DeleteAsync($"/api/products/{product.Id}");
        var getResponse = await admin.GetAsync($"/api/products/{product.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Update_AsAdmin_UpdatesPriceAndStock()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var admin = await factory.CreateAdminClientAsync();
        var request = new ProductRequest
        {
            Name = product.Name,
            Description = product.Description,
            CategoryId = product.CategoryId,
            Price = 1250,
            Stock = 12,
            ExpectedStock = product.Stock
        };

        var response = await admin.PutJsonAsync($"/api/products/{product.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await (await admin.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>();
        Assert.Equal(1250m, updated.Price);
        Assert.Equal(12, updated.Stock);
    }

    [Fact]
    public async Task Update_WithOutdatedStock_DoesNotOverwriteCurrentProduct()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var admin = await factory.CreateAdminClientAsync();
        var request = new ProductRequest
        {
            Name = product.Name,
            Description = product.Description,
            CategoryId = product.CategoryId,
            Price = product.Price,
            Stock = 4,
            ExpectedStock = 5
        };
        Assert.Equal(HttpStatusCode.OK, (await admin.PutJsonAsync($"/api/products/{product.Id}", request)).StatusCode);
        request.Stock = 20;
        request.Name = "Elavult módosítás";

        var response = await admin.PutJsonAsync($"/api/products/{product.Id}", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await (await admin.GetAsync($"/api/products/{product.Id}")).ReadAsync<ProductDto>();
        Assert.Equal(4, saved.Stock);
        Assert.Equal(product.Name, saved.Name);
    }

    [Fact]
    public async Task UpdateAndDelete_AsCustomer_ReturnForbidden()
    {
        var product = await factory.CreateProductAsync(price: 1000, stock: 5);
        var customer = await factory.CreateNewCustomerClientAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PutJsonAsync($"/api/products/{product.Id}", ValidProduct())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.DeleteAsync($"/api/products/{product.Id}")).StatusCode);
    }

    private static ProductRequest ValidProduct() => new()
    {
        Name = "Admin által felvitt termék",
        Description = "Teszt leírás",
        Price = 1990,
        Stock = 10,
        CategoryId = 1
    };
}
