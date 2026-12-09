using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Webshop.Dtos;
using Webshop.Extensions;
using Webshop.Models;
using Webshop.Services;

namespace Webshop.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public class OrdersController(IOrderService orderService) : ControllerBase
{
    [HttpGet("checkout-options")]
    public ActionResult<CheckoutOptionsDto> GetCheckoutOptions() => Ok(orderService.GetCheckoutOptions());

    [HttpPost]
    public async Task<ActionResult<OrderDto>> Place(PlaceOrderRequest request)
    {
        var order = await orderService.PlaceOrderAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> GetMine() =>
        Ok(await orderService.GetForUserAsync(User.GetUserId()));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDto>> GetById(int id) =>
        Ok(await orderService.GetByIdAsync(id, User.GetUserId(), User.IsInRole(Roles.Admin)));

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("all")]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> GetAll() =>
        Ok(await orderService.GetAllAsync());

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<OrderDto>> UpdateStatus(int id, UpdateOrderStatusRequest request) =>
        Ok(await orderService.UpdateStatusAsync(id, request.Status));
}
