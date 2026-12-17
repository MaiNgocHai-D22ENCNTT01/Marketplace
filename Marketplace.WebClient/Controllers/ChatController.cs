using Marketplace.Application.Shopping;
using Marketplace.Application.Chat;
using Marketplace.Application.Catalog;
using Marketplace.WebClient.Services;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ChatController(ShopApi api) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid? shopId, Guid? productId, string? shopName, CancellationToken ct)
    {
        if (!api.SignedIn)
            return RedirectToAction("Login", "Account", new { returnUrl = Url.Action("Index", new { shopId, productId, shopName }) });
        if (!api.HasRole("CUSTOMER") && !api.HasRole("SELLER")) return StatusCode(403);
        if (shopId.HasValue && !api.HasRole("CUSTOMER"))
        {
            TempData["Notice"] = "Open a customer conversation in the inbox below.";
            return RedirectToAction(nameof(Index));
        }
        try
        {
            if (productId.HasValue)
            {
                var detail = await api.Get<ProductDetail>($"api/products/{productId}", ct);
                shopId = detail.Shop.Id;
                shopName = detail.Shop.Name;
                ViewData["Product"] = detail.Product;
            }
            else if (shopId.HasValue)
            {
                var shop = await api.Get<PublicShop>($"api/shops/{shopId}", ct);
                shopName = shop.ShopName;
            }
        }
        catch (HttpRequestException e)
        {
            TempData["Notice"] = e.Message;
            return RedirectToAction(nameof(Index));
        }
        ViewData["ShopId"] = shopId;
        ViewData["ShopName"] = shopName;
        return View();
    }

    // Use the existing server session for chat even when the hub is unreachable.
    [HttpGet("Chat/data/conversations")]
    public Task<IActionResult> Threads(CancellationToken ct) =>
        Forward(() => api.Get<List<ChatThread>>("api/chat/conversations", ct));

    [HttpGet("Chat/data/conversations/{id:guid}/messages")]
    public Task<IActionResult> History(Guid id, Guid? before, CancellationToken ct) =>
        Forward(() => api.Get<List<ChatEntry>>($"api/chat/conversations/{id}/messages" +
            (before.HasValue ? $"?before={before}" : ""), ct));

    [HttpPost("Chat/data/send")]
    public Task<IActionResult> Send([FromBody] SendChat message, CancellationToken ct) =>
        Forward(() => api.SendChat(message, ct));

    [HttpPost("Chat/data/conversations/{id:guid}/read")]
    public Task<IActionResult> Read(Guid id, [FromBody] Guid[] ids, CancellationToken ct) =>
        Forward(async () =>
        {
            await api.Post($"api/chat/conversations/{id}/read", ids, ct);
            return true;
        });

    private async Task<IActionResult> Forward<T>(Func<Task<T>> request)
    {
        if (!api.SignedIn) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest("Check your message and try again.");
        try { return Json(await request()); }
        catch (HttpRequestException e) { return StatusCode((int?)e.StatusCode ?? 502); }
        catch (OperationCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)
        { return StatusCode(504); }
    }

    [HttpPost]
    public IActionResult Token() => api.Session.GetString("jwt") is string token ? Json(new { token }) : Unauthorized();
}
