using Marketplace.Application.Accounts;
using Marketplace.WebClient.Models;
using Marketplace.Application.Shopping;
using Marketplace.WebClient.Services;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

public sealed partial class AccountController(ShopApi api) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Profile(string tab = "profile", CancellationToken ct = default)
    {
        if (!api.SignedIn) return RedirectToAction(nameof(Login), new { returnUrl = "/Account/Profile" });
        try
        {
            if (tab == "password") ViewBag.Providers = await AvailableProviders(ct);
            return View(new AccountProfileModel(await api.Get<ProfileResult>("api/account/profile", ct),
                await api.Get<List<AddressResult>>("api/account/addresses", ct),
                tab is "addresses" or "password" ? tab : "profile"));
        }
        catch (HttpRequestException e)
        {
            TempData["Notice"] = e.Message;
            return api.SignedIn ? RedirectToAction("Index", "Home") : RedirectToAction(nameof(Login));
        }
    }

    [HttpPost]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest input,IFormFile? photo, CancellationToken ct)
    {
        var avatar=await Uploads.Photo(photo,ct);
        if(photo!=null && avatar==null) ModelState.AddModelError("photo","Choose a JPG or PNG up to 2 MB.");
        return await Save("profile", () => api.Change(HttpMethod.Put,"api/account/profile",input with {Avatar=avatar},ct));
    }

    [HttpPost]
    public Task<IActionResult> ChangePassword(PasswordForm input, CancellationToken ct) =>
        Save("password", () => api.Post("api/account/change-password",
            new ChangePasswordRequest(input.CurrentPassword, input.NewPassword), ct));

    [HttpPost]
    public Task<IActionResult> AddAddress(AddAddressRequest input, CancellationToken ct) =>
        Save("addresses", () => api.Post("api/account/addresses", input, ct));

    [HttpPost]
    public Task<IActionResult> SetDefault(Guid id, CancellationToken ct) =>
        Save("addresses", () => api.Change(HttpMethod.Put, $"api/account/addresses/{id}/default", null, ct));

    [HttpPost]
    public Task<IActionResult> DeleteAddress(Guid id, CancellationToken ct) =>
        Save("addresses", () => api.Change(HttpMethod.Delete, $"api/account/addresses/{id}", null, ct));

    private async Task<IActionResult> Save(string tab, Func<Task> change)
    {
        if (!api.SignedIn) return RedirectToAction(nameof(Login), new { returnUrl = "/Account/Profile" });
        if (!ModelState.IsValid)
            TempData["AccountError"] = "Check the required fields, field lengths, phone number and password confirmation.";
        else
        {
            try { await change(); TempData["AccountSuccess"] = "Changes saved."; }
            catch (HttpRequestException e) { TempData["AccountError"] = e.Message; }
        }
        return RedirectToAction(nameof(Profile), new { tab });
    }

    [HttpGet] public Task<IActionResult> Login(string? returnUrl, CancellationToken ct) =>
        LoginPage(null, returnUrl, ct);

    private async Task<IActionResult> LoginPage(string? email, string? returnUrl, CancellationToken ct)
    {
        ViewBag.Email = email;
        ViewBag.ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        ViewBag.Providers = await AvailableProviders(ct);
        return View("Login");
    }
    private async Task<IActionResult> EmailForm(CancellationToken ct)
    {
        try { ViewBag.MailReady=await api.Get<bool>("api/auth/mail-ready",ct); }
        catch(HttpRequestException) { ViewBag.MailReady=false; }
        return View();
    }

    [HttpGet] public Task<IActionResult> Reset(CancellationToken ct) => EmailForm(ct);
    [HttpGet] public Task<IActionResult> Register(CancellationToken ct) => EmailForm(ct);
    [HttpPost] public async Task<IActionResult> SendCode(string email,string purpose,CancellationToken ct)
    {
        try
        {
            await api.Post("api/auth/code",new { email,purpose },ct);
            TempData["Notice"]="Check your inbox for a code. Wait 60 seconds before requesting another.";
            TempData["Email"]=email;
        }
        catch(HttpRequestException) { TempData["Notice"]="Check the email address or contact support if email delivery is unavailable."; }
        return RedirectToAction(purpose=="register"?nameof(Register):nameof(Reset));
    }

    [HttpPost] public async Task<IActionResult> Reset(string email,string password,string code,CancellationToken ct)
    {
        try { await api.Post("api/auth/reset",new {email,password,code},ct); TempData["Notice"]="Password updated."; return RedirectToAction(nameof(Login)); }
        catch(HttpRequestException e) { TempData["Notice"]=e.Message; return await EmailForm(ct); }
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterRequest input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await EmailForm(ct);
        try
        {
            await api.Post("api/auth/register", input, ct);
            return await Login(new LoginRequest(input.Email,input.Password),null,ct);
        }
        catch (HttpRequestException e) { ModelState.AddModelError("", e.Message); return await EmailForm(ct); }
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginRequest input, string? returnUrl, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try { return Complete(await api.Authenticate("api/auth/login", input, ct), returnUrl); }
            catch (HttpRequestException ex)
            {
                ModelState.AddModelError("", ex.StatusCode == System.Net.HttpStatusCode.Unauthorized
                    ? "Check your email and password. After five failed attempts, wait 15 minutes."
                    : "Sign-in is temporarily unavailable. Please try again.");
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            { ModelState.AddModelError("", "The request timed out. Please try again."); }
        }
        return await LoginPage(input.Email, returnUrl, ct);
    }

    private IActionResult Complete(LoginResult result, string? returnUrl)
    {
        api.Session.Remove("social-flow");
        api.Session.SetString("jwt", result.Token);
        api.Session.SetString("roles", string.Join(",", result.Roles));
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public IActionResult Logout()
    {
        api.Session.Clear();
        return RedirectToAction("Index", "Home");
    }
}
