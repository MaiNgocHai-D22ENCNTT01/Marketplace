using System.Diagnostics;
using Marketplace.Application.Catalog;
using Marketplace.WebClient.Models;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

public class HomeController(IHttpClientFactory clients) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var q = Request.Query;
        var args = new Dictionary<string, string?>();
        foreach (var key in new[] { "keyword", "categoryId", "brand", "minPrice", "maxPrice", "rating", "page", "limit" })
            if (q.ContainsKey(key)) args[key] = q[key];
        args["category"] = q["category"].FirstOrDefault() ?? q["industry"].FirstOrDefault();
        args["sortBy"] = q["sortBy"].FirstOrDefault() ?? q["sort"].FirstOrDefault();
        var path = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("api/products/search", args);
        try
        {
            using var client = clients.CreateClient("Marketplace");
            using var response = await client.GetAsync(path, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.BadRequest)
                ViewBag.InvalidFilter = true;
            else
            {
                response.EnsureSuccessStatusCode();
                var result = await response.Content.ReadFromJsonAsync<ProductPage>(EnglishCatalog.Options, cancellationToken);
                if (result != null) return View(result);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException ||
                                   ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            ViewBag.ApiReady = false;
        }
        return View(new ProductPage([], 0, 1, 24, []));
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel
    {
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
    });
}

