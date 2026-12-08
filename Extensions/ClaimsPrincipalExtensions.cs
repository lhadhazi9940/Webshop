using System.Security.Claims;
using Webshop.Services;

namespace Webshop.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string GetUserId(this ClaimsPrincipal user) =>
        user.FindFirst(AppClaimTypes.UserId)?.Value
        ?? throw new InvalidOperationException("A tokenben nincs felhasználói azonosító.");
}
