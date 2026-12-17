using Marketplace.Application.Shopping;
using Marketplace.WebClient.Services;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

public sealed class OrdersController(ShopApi api) : ChannelController(api)
{
    [HttpPost] public Task<IActionResult> Cancel(Guid id,string reason,CancellationToken ct) =>
        Submit(HttpMethod.Put,$"api/orders/{id}/cancel?reason={Uri.EscapeDataString(reason??"")}",null,"Order canceled and stock restored.",ct);
    [HttpPost] public Task<IActionResult> Confirm(Guid id,CancellationToken ct) =>
        Submit(HttpMethod.Put,$"api/orders/{id}/confirm-delivery",null,"Delivery confirmed.",ct);
    [HttpPost] public Task<IActionResult> EditReview(ReviewInput input,CancellationToken ct) =>
        Submit(HttpMethod.Put,"api/reviews",input,"Review updated.",ct);
    [HttpPost] public Task<IActionResult> Review(ReviewInput input,CancellationToken ct) =>
        Submit(HttpMethod.Post,"api/reviews",input,"Review submitted.",ct);
    [HttpPost] public async Task<IActionResult> RegisterShop(ShopInput input,IFormFile? proof,CancellationToken ct) =>
        await Submit(HttpMethod.Post,"api/seller/register-shop",input with {Document=await Uploads.Photo(proof,ct)},"Shop submitted for approval.",ct);
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (Api.SignedIn)
        {
            try { return View(await Api.Get<List<PurchasedOrder>>("api/orders/my-orders", ct)); }
            catch (HttpRequestException e)
            {
                TempData["Notice"] = e.Message;
                if (Api.SignedIn) return RedirectToAction("Index", "Home");
            }
        }
        return RedirectToAction("Login", "Account", new { returnUrl = Url.Action("Index") });
    }
}
