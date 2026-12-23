using System.Net;
using Marketplace.Application.Chat;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Marketplace.Application.Shopping;

namespace Marketplace.WebClient.Services;

public sealed class ShopApi(IHttpClientFactory clients, IHttpContextAccessor accessor)
{
    private Task<List<Marketplace.Application.Catalog.ProductSummary>>? wishlist;
    private HashSet<Guid>? wishlistIds;
    public Task<List<Marketplace.Application.Catalog.ProductSummary>> Wishlist(CancellationToken ct) =>
        wishlist ??= Get<List<Marketplace.Application.Catalog.ProductSummary>>("api/wishlists", ct);
    public async Task<HashSet<Guid>> WishlistIds(CancellationToken ct) =>
        wishlistIds ??= (await Wishlist(ct)).Select(p => p.Id).ToHashSet();

    public ISession Session => accessor.HttpContext!.Session;
    public bool SignedIn => Session.GetString("jwt") is not null;
    public bool HasRole(string role) => Session.GetString("roles")?.Split(',').Contains(role) == true;

    public async Task<Marketplace.Application.Catalog.WishlistStatus> ToggleWishlist(Guid id, CancellationToken ct)
    {
        using var client = Client();
        using var response = await client.PostAsync($"api/wishlists/toggle/{id}", null, ct);
        await Check(response, ct);
        return (await response.Content.ReadFromJsonAsync<Marketplace.Application.Catalog.WishlistStatus>(ct))!;
    }

    public async Task Change(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var client = Client();
        using var request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        await Check(response, ct);
    }

    private HttpClient Client()
    {
        var client = clients.CreateClient("Marketplace");
        if (Session.GetString("jwt") is string token)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task<T> Get<T>(string path, CancellationToken ct)
    {
        using var client = Client();
        using var response = await client.GetAsync(path, ct);
        await Check(response, ct);
        return (await response.Content.ReadFromJsonAsync<T>(EnglishCatalog.Options, ct))!;
    }

    public async Task<CheckoutResult> SubmitCart(ShippingAddress input,CancellationToken ct, bool preview)
    {
        using var client=Client();
        using var response=await client.PostAsJsonAsync(preview ? "api/orders/quote" : "api/orders/checkout",input,ct);
        await Check(response,ct);
        return (await response.Content.ReadFromJsonAsync<CheckoutResult>(ct))!;
    }

    public async Task<LoginResult> Authenticate(string path, object input, CancellationToken ct)
    {
        using var client = Client();
        using var response = await client.PostAsJsonAsync(path, input, ct);
        await Check(response, ct);
        return (await response.Content.ReadFromJsonAsync<LoginResult>(ct))!;
    }

    public async Task<ChatEntry> SendChat(SendChat message, CancellationToken ct)
    {
        using var client = Client();
        using var response = await client.PostAsJsonAsync("api/chat/send", message, ct);
        await Check(response, ct);
        return (await response.Content.ReadFromJsonAsync<ChatEntry>(ct))!;
    }

    public async Task Post<T>(string path, T body, CancellationToken ct)
    {
        using var client = Client();
        using var response = await client.PostAsJsonAsync(path, body, ct);
        await Check(response, ct);
    }

    public async Task Remove(Guid variantId, CancellationToken ct)
    {
        using var client = Client();
        using var response = await client.DeleteAsync($"api/cart/items/{variantId}", ct);
        await Check(response, ct);
    }

    private async Task Check(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode == HttpStatusCode.Unauthorized) Session.Clear();
        var message = response.StatusCode switch
        {
            HttpStatusCode.Conflict => (await response.Content.ReadAsStringAsync(ct)).Trim('"'),
            HttpStatusCode.Forbidden => "You do not have permission to perform this action.",
            HttpStatusCode.Unauthorized => "Check your sign-in details.",
            HttpStatusCode.BadRequest => "Check your entries and try again.",
            _ => "Could not load Marketplace data."
        };
        throw new HttpRequestException(message, null, response.StatusCode);
    }
}
