using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Marketplace.Application.Accounts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Marketplace.WebClient.Controllers;

public sealed partial class AccountController
{
    private sealed record Flow(string State, string Provider, string Verifier, string? ReturnUrl, bool Link, DateTime Expires);

    private async Task<SocialProvider[]> AvailableProviders(CancellationToken ct)
    {
        try { return await api.Get<SocialProvider[]>("api/auth/providers", ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException) { return []; }
    }

    [HttpPost]
    public async Task<IActionResult> Social(string provider, string? returnUrl, bool link, CancellationToken ct)
    {
        if (link && !api.SignedIn) return RedirectToAction(nameof(Login));
        var service = (await AvailableProviders(ct)).SingleOrDefault(p => p.Name == provider);
        if (service == null) return SocialError("This sign-in method is unavailable.", null);
        var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
        var flow = new Flow(state, provider, verifier, Url.IsLocalUrl(returnUrl) ? returnUrl : null, link, DateTime.UtcNow.AddMinutes(10));
        api.Session.SetString("social-flow", JsonSerializer.Serialize(flow));
        var google = provider == "Google";
        var parameters = new Dictionary<string,string?> {
            ["client_id"] = service.ClientId, ["redirect_uri"] = service.Callback, ["state"] = state,
            ["response_type"] = "code", ["scope"] = google ? "openid email profile" : "public_profile,email"
        };
        if (google)
        {
            parameters["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            parameters["code_challenge_method"] = "S256";
            parameters["prompt"] = "select_account";
        }
        return Redirect(QueryHelpers.AddQueryString(google ? "https://accounts.google.com/o/oauth2/v2/auth"
            : "https://www.facebook.com/v24.0/dialog/oauth", parameters));
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> SocialCallback(string id, string? state, string? code, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var saved = api.Session.GetString("social-flow");
        var flow = saved == null ? null : JsonSerializer.Deserialize<Flow>(saved);
        if (flow == null || flow.Expires <= DateTime.UtcNow || flow.Provider != id || state != flow.State)
            return SocialError("This sign-in link expired or is invalid. Please start again.", null);
        api.Session.Remove("social-flow");
        if (string.IsNullOrWhiteSpace(code)) return SocialError($"{id} sign-in was cancelled.", flow);
        try
        {
            var result = await api.Authenticate("api/auth/social", new SocialCode(id, code, flow.Verifier, flow.Link), ct);
            if (flow.Link) TempData["Notice"] = $"{id} connected successfully.";
            return Complete(result, flow.Link ? "/Account/Profile?tab=password" : flow.ReturnUrl);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Conflict)
        { return SocialError(ex.Message, flow); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        { return SocialError($"Could not complete {id} sign-in. Please try again.", flow); }
    }

    private IActionResult SocialError(string message, Flow? flow)
    {
        TempData["Notice"] = message;
        return flow?.Link == true && api.SignedIn
            ? RedirectToAction(nameof(Profile), new { tab = "password" })
            : RedirectToAction(nameof(Login), new { returnUrl = flow?.ReturnUrl });
    }
}
