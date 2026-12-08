using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Webshop.Data;
using Webshop.Dtos;

namespace Webshop.Tests;

public static class TestHelpers
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(Json)
        ?? throw new InvalidOperationException("Üres válasz érkezett.");

    public static Task<HttpResponseMessage> PostJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PostAsJsonAsync(url, body, Json);

    public static Task<HttpResponseMessage> PutJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PutAsJsonAsync(url, body, Json);

    public static async Task<HttpClient> CreateAdminClientAsync(this WebshopApiFactory factory) =>
        await factory.CreateLoggedInClientAsync(DbSeeder.AdminEmail, DbSeeder.AdminPassword);

    public static async Task<HttpClient> CreateLoggedInClientAsync(
        this WebshopApiFactory factory, string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.PostJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });
        response.EnsureSuccessStatusCode();

        var auth = await response.ReadAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    public static async Task<HttpClient> CreateNewCustomerClientAsync(this WebshopApiFactory factory)
    {
        var client = factory.CreateClient();
        var request = new RegisterRequest
        {
            Email = $"teszt_{Guid.NewGuid():N}@example.com",
            Password = "Teszt123!",
            FullName = "Teszt Elek"
        };

        var response = await client.PostJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();

        var auth = await response.ReadAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    public static async Task<ProductDto> CreateProductAsync(this WebshopApiFactory factory, decimal price, int stock)
    {
        var admin = await factory.CreateAdminClientAsync();
        var categories = await (await admin.GetAsync("/api/categories")).ReadAsync<List<CategoryDto>>();

        var response = await admin.PostJsonAsync("/api/products", new ProductRequest
        {
            Name = $"Tesztermék {Guid.NewGuid():N}",
            Description = "Teszteléshez",
            Price = price,
            Stock = stock,
            CategoryId = categories[0].Id
        });
        response.EnsureSuccessStatusCode();

        return await response.ReadAsync<ProductDto>();
    }
}
