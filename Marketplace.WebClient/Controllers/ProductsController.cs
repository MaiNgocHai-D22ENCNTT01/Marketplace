using Marketplace.WebClient.Models;
using System.Net;
using Marketplace.Application.Shopping;
using Marketplace.WebClient.Services;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

public sealed class ProductsController(ShopApi api, IHttpClientFactory clients) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Suggestions(string? q, CancellationToken ct)
    {
        if (q?.Trim().Length is not (>= 2 and <= 256)) return NoContent();
        var rows = await api.Get<List<Marketplace.Application.Catalog.ProductSummary>>(
            "api/products/suggestions?q=" + Uri.EscapeDataString(q), ct);
        return PartialView("_Suggestions", rows);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Visual(List<IFormFile> file, CancellationToken ct)
    {
        if (file.Count is < 1 or > 4 || file.Any(f => f.Length == 0) || file.Sum(f => f.Length) > 5 * 1024 * 1024)
        {
            ViewData["Error"] = "Choose one to four items totaling up to 5 MiB.";
            return View(Array.Empty<VisualItem>());
        }
        using var client = clients.CreateClient("Marketplace");
        if (HttpContext.Connection.RemoteIpAddress is { } ip)
            client.DefaultRequestHeaders.Add("X-Forwarded-For", ip.ToString());
        if (api.Session.GetString("jwt") is string jwt)
            client.DefaultRequestHeaders.Authorization = new("Bearer", jwt);

        // Read shared multipart streams sequentially, then search independently in selection order.
        var crops = new List<byte[]>();
        foreach (var part in file)
        {
            using var buffer = new MemoryStream((int)part.Length);
            await part.CopyToAsync(buffer, ct);
            crops.Add(buffer.ToArray());
        }
        var items = await Task.WhenAll(crops.Select(bytes => SearchItem(client, bytes, ct)));
        if (items.All(item => item.RateLimited)) Response.StatusCode = 429;
        return View(items);
    }

    private static async Task<VisualItem> SearchItem(HttpClient client, byte[] bytes, CancellationToken ct)
    {
        try
        {
            using var data = new MultipartFormDataContent();
            data.Add(new ByteArrayContent(bytes), "file", "upload");
            using var response = await client.PostAsync("api/products/visual-search", data, ct);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<Marketplace.Application.Catalog.VisualResult>(
                    EnglishCatalog.Options, ct);
                if (result?.Products != null) return new(result, null);
            }
            return response.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => new(null, "Too many searches. Try again in a minute.", true),
                HttpStatusCode.BadRequest => new(null, "Not enough image detail. Try a clearer crop."),
                _ => new(null, "Search unavailable for this item. Please try again.")
            };
        }
        catch (HttpRequestException) { return new(null, "Could not connect to the API."); }
        catch (System.Text.Json.JsonException) { return new(null, "Could not read the search results."); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new(null, "The request timed out."); }
    }

    public async Task<IActionResult> Detail(Guid id, bool clicked, int? rating, bool withImages, bool withComment, CancellationToken ct, int page = 1)
    {
        if (rating is < 1 or > 5 || page is < 1 or > 1000000) return BadRequest();
        try
        {
            var detail = await api.Get<ProductDetail>($"api/products/{id}?clicked={clicked}", ct);
            ViewData["Reviews"] = await api.Get<ProductReviews>(
                $"api/products/{id}/reviews?page={page}&withImages={withImages}&withComment={withComment}&rating={rating}", ct);
            ViewData["WithComment"] = withComment;
            ViewData["Rating"] = rating;
            ViewData["WithImages"] = withImages;
            ViewData["ProductId"] = id;
            return View(detail);
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { return NotFound(); }
    }
}
