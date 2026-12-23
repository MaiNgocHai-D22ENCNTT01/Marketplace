using Marketplace.Application.Shopping;
using Marketplace.WebClient.Services;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

public sealed class CartController(ShopApi api) : Controller
{
    private IActionResult Login(string? returnUrl) => RedirectToAction("Login", "Account", new { returnUrl });

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (!api.SignedIn) return Login(Url.Action("Index"));
        try
        {
            var cart = await api.Get<CartResult>("api/cart", ct);
            try { ViewData["Addresses"] = await api.Get<List<Marketplace.Application.Accounts.AddressResult>>("api/account/addresses", ct); }
            catch (HttpRequestException) { ViewData["AddressWarning"] = "Your saved addresses could not be loaded. Enter a shipping address below."; }
            return View(cart);
        }
        catch (HttpRequestException e)
        {
            TempData["Notice"] = e.Message;
            return api.SignedIn ? RedirectToAction("Index", "Home") : Login(Url.Action("Index"));
        }
    }

    [HttpPost]
    public async Task<IActionResult> Add(Guid productId, AddItemRequest input, CancellationToken ct)
    {
        if (!api.SignedIn) return Login(Url.Action("Detail", "Products", new { id = productId }));
        if (ModelState.IsValid)
        {
            try { await api.Post("api/cart/items", input, ct); return RedirectToAction("Index"); }
            catch (HttpRequestException e) { TempData["Notice"] = e.Message; }
        }
        else TempData["Notice"] = "Invalid quantity.";
        return RedirectToAction("Detail", "Products", new { id = productId });
    }

    [HttpPost]
    public async Task<IActionResult> Update(Guid id, AddItemRequest input, CancellationToken ct)
    {
        try { await api.Change(HttpMethod.Put,$"api/cart/items/{id}",input,ct); }
        catch (HttpRequestException e) { TempData["Notice"] = e.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove(Guid variantId, CancellationToken ct)
    {
        if (!api.SignedIn) return Login(Url.Action("Index"));
        try { await api.Remove(variantId, ct); }
        catch (HttpRequestException e) { TempData["Notice"] = e.Message; }
        return RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> Quote(ShippingAddress input,CancellationToken ct)
    {
        if (!api.SignedIn || input.Selected is not {Length: >0}) return BadRequest("Select at least one item.");
        try { return Json(await api.SubmitCart(input with { RecipientName="Quote", Phone="0900000000", DetailAddress="Quote" },ct,true)); }
        catch(HttpRequestException e) { return BadRequest(e.Message); }
    }

    [HttpPost]
    public async Task<IActionResult> Checkout(ShippingAddress input, CancellationToken ct)
    {
        if (!api.SignedIn) return Login(Url.Action("Index"));
        if (input.Selected is not { Length: >0 })
        {
            TempData["Notice"]="Select at least one item.";
            return RedirectToAction(nameof(Index));
        }
        if (ModelState.IsValid)
        {
            try
            {
                var result = await api.SubmitCart(input, ct, false);
                if (result.PaymentUrl != null) return Redirect(result.PaymentUrl);
                TempData["Notice"] = "Order placed.";
                return RedirectToAction("Index", "Orders");
            }
            catch (HttpRequestException e) { TempData["Notice"] = e.Message; }
        }
        else TempData["Notice"] = "Enter a complete address and a valid phone number.";
        return RedirectToAction("Index");
    }
}
