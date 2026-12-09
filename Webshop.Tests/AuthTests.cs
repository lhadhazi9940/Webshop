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

    [Fact]
    public async Task Profile_RequiresLogin()
    {
        var client = factory.CreateClient();
        var request = new UpdateProfileRequest { FullName = "Teszt" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutJsonAsync("/api/auth/profile", request)).StatusCode);
    }

    [Fact]
    public async Task Profile_CanUpdateAndClearOptionalFields_WithoutAffectingOtherUsers()
    {
        var customer = await factory.CreateNewCustomerClientAsync();
        var other = await factory.CreateNewCustomerClientAsync();
        var request = new UpdateProfileRequest
        {
            FullName = "Új Név",
            PhoneNumber = "+36 30 123 4567",
            BillingAddress = "1111 Budapest, Számlázási utca 1.",
            ShippingAddress = "7621 Pécs, Szállítási utca 2."
        };

        var response = await customer.PutJsonAsync("/api/auth/profile", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await (await customer.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>();
        Assert.Equal(request.FullName, profile.FullName);
        Assert.Equal(request.PhoneNumber, profile.PhoneNumber);
        Assert.Equal(request.BillingAddress, profile.BillingAddress);
        Assert.Equal(request.ShippingAddress, profile.ShippingAddress);
        var otherProfile = await (await other.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>();
        Assert.NotEqual(profile.FullName, otherProfile.FullName);
        Assert.Null(otherProfile.BillingAddress);
        Assert.Equal(HttpStatusCode.OK, (await customer.PutJsonAsync("/api/auth/profile", new UpdateProfileRequest { FullName = "Új Név" })).StatusCode);
        var cleared = await (await customer.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>();
        Assert.Null(cleared.PhoneNumber);
        Assert.Null(cleared.BillingAddress);
        Assert.Null(cleared.ShippingAddress);
    }

    [Theory]
    [InlineData("12345", "1111 Budapest", "7621 Pécs")]
    [InlineData("+36 30 123 4567", "231231", "7621 Pécs")]
    [InlineData("+36 30 123 4567", "1111 Budapest", "Budapest")]
    public async Task Profile_InvalidFields_DoNotChangeStoredData(string phone, string billing, string shipping)
    {
        var customer = await factory.CreateNewCustomerClientAsync();
        var before = await (await customer.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>();
        var response = await customer.PutJsonAsync("/api/auth/profile", new UpdateProfileRequest
        {
            FullName = "Új Név",
            PhoneNumber = phone,
            BillingAddress = billing,
            ShippingAddress = shipping
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var after = await (await customer.GetAsync("/api/auth/profile")).ReadAsync<ProfileDto>();
        Assert.Equal(before, after);
    }
}
