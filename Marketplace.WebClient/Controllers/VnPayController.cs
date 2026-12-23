using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

[Route("payments/vnpay"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VnPayController(IHttpClientFactory clients) : Controller
{
    // The API can be private on Render. Relay the original query without merchant credentials.
    [HttpGet("ipn")]
    public async Task<IActionResult> Notify(CancellationToken ct)
    {
        using var client = clients.CreateClient("Marketplace");
        var json = await client.GetStringAsync("api/payments/vnpay/ipn" + Request.QueryString, ct);
        return Content(json, "application/json");
    }

    [HttpGet("return")]
    public async Task<IActionResult> Return(CancellationToken ct)
    {
        using var client = clients.CreateClient("Marketplace");
        try
        {
            var data = await client.GetFromJsonAsync<Dictionary<string,string>>(
                "api/payments/vnpay/return" + Request.QueryString, ct);
            TempData["Notice"] = data?.GetValueOrDefault("state") switch
            {
                "PAID" => "VNPAY payment confirmed.",
                "UNPAID" => "Waiting for VNPAY confirmation. Refresh My orders shortly.",
                "FAILED" or "interrupted" => "VNPAY payment was canceled or unsuccessful. Check My orders before placing another order.",
                _ => "Could not verify the VNPAY response. Check My orders."
            };
        }
        catch (HttpRequestException) { TempData["Notice"] = "Payment status unavailable. Check My orders shortly."; }
        return RedirectToAction("Index", "Orders");
    }
}
