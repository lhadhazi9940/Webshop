using System.Net;
using Webshop.Dtos;

namespace Webshop.Tests;

public class CategoryTests(WebshopApiFactory factory) : IClassFixture<WebshopApiFactory>
{
    [Fact]
    public async Task Admin_CanCreateUpdateAndDeleteEmptyCategory()
    {
        var admin = await factory.CreateAdminClientAsync();
        var request = new CategoryRequest { Name = $"Kategória {Guid.NewGuid():N}", Description = "Leírás" };

        var create = await admin.PostJsonAsync("/api/categories", request);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var category = await create.ReadAsync<CategoryDto>();
        request.Description = "Módosított leírás";
        var update = await admin.PutJsonAsync($"/api/categories/{category.Id}", request);

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(request.Description, (await update.ReadAsync<CategoryDto>()).Description);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/categories/{category.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/categories/{category.Id}")).StatusCode);
    }

    [Fact]
    public async Task Category_WithDeletedProduct_CannotBeDeleted()
    {
        var admin = await factory.CreateAdminClientAsync();
        var create = await admin.PostJsonAsync("/api/categories", new CategoryRequest { Name = $"Kategória {Guid.NewGuid():N}" });
        var category = await create.ReadAsync<CategoryDto>();
        var product = await admin.PostJsonAsync("/api/products", new ProductRequest
        {
            Name = "Teszttermék",
            Price = 1000,
            Stock = 1,
            CategoryId = category.Id
        });
        var productId = (await product.ReadAsync<ProductDto>()).Id;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/categories/{category.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/products/{productId}")).StatusCode);

        var response = await admin.DeleteAsync($"/api/categories/{category.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CategoryWrites_AsCustomer_ReturnForbidden()
    {
        var customer = await factory.CreateNewCustomerClientAsync();
        var request = new CategoryRequest { Name = "Teszt" };

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostJsonAsync("/api/categories", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PutJsonAsync("/api/categories/1", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.DeleteAsync("/api/categories/1")).StatusCode);
    }
}
