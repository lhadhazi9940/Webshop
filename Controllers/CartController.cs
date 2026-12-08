using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Webshop.Dtos;
using Webshop.Extensions;
using Webshop.Services;

namespace Webshop.Controllers;

[ApiController]
[Authorize]
[Route("api/cart")]
public class CartController(ICartService cartService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CartDto>> Get() =>
        Ok(await cartService.GetAsync(User.GetUserId()));

    [HttpPost("items")]
    public async Task<ActionResult<CartDto>> AddItem(AddCartItemRequest request) =>
        Ok(await cartService.AddItemAsync(User.GetUserId(), request));

    [HttpPut("items/{productId:int}")]
    public async Task<ActionResult<CartDto>> UpdateItem(int productId, UpdateCartItemRequest request) =>
        Ok(await cartService.UpdateItemAsync(User.GetUserId(), productId, request.Quantity));

    [HttpDelete("items/{productId:int}")]
    public async Task<ActionResult<CartDto>> RemoveItem(int productId) =>
        Ok(await cartService.RemoveItemAsync(User.GetUserId(), productId));

    [HttpDelete]
    public async Task<IActionResult> Clear()
    {
        await cartService.ClearAsync(User.GetUserId());
        return NoContent();
    }
}
