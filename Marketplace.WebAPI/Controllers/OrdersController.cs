using Marketplace.Application.Shopping;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebAPI.Controllers;

[ApiController, Authorize(Roles = "CUSTOMER"), Route("api/orders")]
public sealed class OrdersController(ShoppingService shopping, VnPay gateway) : ControllerBase
{
    [HttpPost("checkout")]
    public async Task<ActionResult<CheckoutResult>> Checkout(ShippingAddress input, CancellationToken ct)
    {
        try { return await shopping.Checkout(Guid.Parse(User.Identity!.Name!), input, ct, pay: (id, amount) =>
            gateway.Create(id, amount, HttpContext.Connection.RemoteIpAddress)); }
        catch (ShoppingConflict e) { return Conflict(e.Message); }
    }

    [HttpPost("quote")]
    public Task<CheckoutResult> Quote(ShippingAddress input,CancellationToken ct) =>
        shopping.Checkout(Guid.Parse(User.Identity!.Name!),input,ct,true, gateway.Available ? (id, amount) => gateway.Create(id, amount, null) : null);

    [HttpGet("my-orders")]
    public Task<List<PurchasedOrder>> History(CancellationToken ct) =>
        shopping.History(Guid.Parse(User.Identity!.Name!), ct);
}
