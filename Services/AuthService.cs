using Microsoft.AspNetCore.Identity;
using Webshop.Dtos;
using Webshop.Exceptions;
using Webshop.Models;

namespace Webshop.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<UserDto> GetUserAsync(string userId);
    Task<ProfileDto> GetProfileAsync(string userId);
    Task<ProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest request);
}

public class AuthService(UserManager<ApplicationUser> userManager, ITokenService tokenService) : IAuthService
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        if (await userManager.FindByEmailAsync(request.Email) is not null)
        {
            throw new BusinessRuleException("Ezzel az e-mail címmel már regisztráltak.");
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName.Trim()
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            throw new BusinessRuleException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        await userManager.AddToRoleAsync(user, Roles.Customer);

        return await CreateAuthResponseAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null || !await userManager.CheckPasswordAsync(user, request.Password))
        {
            throw new InvalidCredentialsException();
        }

        return await CreateAuthResponseAsync(user);
    }

    public async Task<UserDto> GetUserAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId)
            ?? throw new NotFoundException("A felhasználó nem található.");

        return await ToUserDtoAsync(user);
    }

    public async Task<ProfileDto> GetProfileAsync(string userId)
    {
        var user = await FindUserAsync(userId);
        return ToProfileDto(user);
    }

    public async Task<ProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest request)
    {
        var user = await FindUserAsync(userId);
        user.FullName = request.FullName.Trim();
        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        if (user.PhoneNumber != phone)
            user.PhoneNumberConfirmed = false;
        user.PhoneNumber = phone;
        user.BillingAddress = string.IsNullOrWhiteSpace(request.BillingAddress) ? null : request.BillingAddress.Trim();
        user.ShippingAddress = string.IsNullOrWhiteSpace(request.ShippingAddress) ? null : request.ShippingAddress.Trim();
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
            throw new BusinessRuleException(string.Join(" ", result.Errors.Select(e => e.Description)));
        return ToProfileDto(user);
    }

    private async Task<ApplicationUser> FindUserAsync(string userId) =>
        await userManager.FindByIdAsync(userId) ?? throw new NotFoundException("A felhasználó nem található.");

    private static ProfileDto ToProfileDto(ApplicationUser user) =>
        new(user.FullName, user.PhoneNumber, user.BillingAddress, user.ShippingAddress);

    private async Task<AuthResponse> CreateAuthResponseAsync(ApplicationUser user)
    {
        var userDto = await ToUserDtoAsync(user);
        var (token, expiresAt) = tokenService.CreateToken(user, userDto.Roles);
        return new AuthResponse(token, expiresAt, userDto);
    }

    private async Task<UserDto> ToUserDtoAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return new UserDto(user.Id, user.Email ?? string.Empty, user.FullName, roles.ToList());
    }
}
