using Marketplace.Application.Shopping;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebAPI.Controllers;

[ApiController, Authorize(Roles = "CUSTOMER"), Route("api/cart")]
public sealed class CartController(ShoppingService shopping, VnPay gateway) : ControllerBase
{
    private Guid Buyer => Guid.Parse(User.Identity!.Name!);
    [HttpGet]
    public async Task<CartResult> Get(CancellationToken ct) =>
        (await shopping.ReadCart(Buyer, ct)) with { VnPayAvailable = gateway.Available };

    [HttpPost("items")]
    public async Task<IActionResult> Add(AddItemRequest input, CancellationToken ct)
    {
        try { await shopping.Add(Buyer, input, ct); return NoContent(); }
        catch (ShoppingConflict e) { return Conflict(e.Message); }
    }

    [HttpPut("items/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, AddItemRequest input, CancellationToken ct)
    {
        await shopping.Update(Buyer,id,input,ct);
        return NoContent();
    }

    [HttpDelete("items/{variantId:guid}")]
    public async Task<IActionResult> Remove(Guid variantId, CancellationToken ct)
    {
        try { await shopping.Remove(Buyer, variantId, ct); return NoContent(); }
        catch (ShoppingConflict e) { return Conflict(e.Message); }
    }
}
