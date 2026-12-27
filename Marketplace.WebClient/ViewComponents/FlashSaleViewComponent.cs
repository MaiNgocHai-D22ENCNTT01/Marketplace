using System.Net;
using Marketplace.Application.Shopping;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.ViewComponents;

public sealed class FlashSaleViewComponent(IHttpClientFactory clients, ILogger<FlashSaleViewComponent> log) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        using var client = clients.CreateClient("Marketplace");
        client.Timeout = TimeSpan.FromSeconds(6);
        var ct = HttpContext.RequestAborted;
        try
        {
            using var response = await client.GetAsync("api/flash-sales/schedule", ct);
            // During a rolling deployment the API may still expose only the current slot.
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                using var current = await client.GetAsync("api/flash-sales/current", ct);
                current.EnsureSuccessStatusCode();
                var slots = new List<SaleWindow>();
                if (current.StatusCode != HttpStatusCode.NoContent &&
                    await current.Content.ReadFromJsonAsync<SaleWindow>(EnglishCatalog.Options, ct) is { } slot)
                    slots.Add(slot);
                return View(slots);
            }
            response.EnsureSuccessStatusCode();
            return View(await response.Content.ReadFromJsonAsync<List<SaleWindow>>(EnglishCatalog.Options, ct) ?? []);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Unable to load flash sale schedule");
            ViewBag.SaleUnavailable = true;
            return View(new List<SaleWindow>());
        }
    }
}
