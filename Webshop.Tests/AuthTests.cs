using System.Net;
using Webshop.Data;
using Webshop.Dtos;
using Webshop.Models;

namespace Webshop.Tests;

public class AuthTests(WebshopApiFactory factory) : IClassFixture<WebshopApiFactory>
{
    [Fact]
    public async Task Register_WithValidData_ReturnsTokenAndCustomerRole()
    {
        var client = factory.CreateClient();
        var request = new RegisterRequest
        {
            Email = $"uj_{Guid.NewGuid():N}@example.com",
            Password = "Jelszo123!",
            FullName = "Új Felhasználó"
        };

        var response = await client.PostJsonAsync("/api/auth/register", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.ReadAsync<AuthResponse>();
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.Equal(request.Email, auth.User.Email);
        Assert.Contains(Roles.Customer, auth.User.Roles);
    }

    [Fact]
    public async Task Register_WithExistingEmail_ReturnsBadRequest()
    {
        var client = factory.CreateClient();
        var request = new RegisterRequest
        {
            Email = DbSeeder.CustomerEmail,
            Password = "Jelszo123!",
            FullName = "Másik Vásárló"
        };

        var response = await client.PostJsonAsync("/api/auth/register", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithInvalidEmail_ReturnsBadRequest()
    {
        var client = factory.CreateClient();
        var request = new RegisterRequest { Email = "nem-email", Password = "Jelszo123!", FullName = "Valaki" };

        var response = await client.PostJsonAsync("/api/auth/register", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_AsAdmin_ReturnsAdminRole()
    {
        var client = factory.CreateClient();
        var request = new LoginRequest { Email = DbSeeder.AdminEmail, Password = DbSeeder.AdminPassword };

        var response = await client.PostJsonAsync("/api/auth/login", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.ReadAsync<AuthResponse>();
        Assert.Contains(Roles.Admin, auth.User.Roles);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        var client = factory.CreateClient();
        var request = new LoginRequest { Email = DbSeeder.CustomerEmail, Password = "RosszJelszo1!" };

        var response = await client.PostJsonAsync("/api/auth/login", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithToken_ReturnsCurrentUser()
    {
        var client = await factory.CreateLoggedInClientAsync(DbSeeder.CustomerEmail, DbSeeder.CustomerPassword);

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = await response.ReadAsync<UserDto>();
        Assert.Equal(DbSeeder.CustomerEmail, user.Email);
    }
}
