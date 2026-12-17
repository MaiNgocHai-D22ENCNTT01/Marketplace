using Marketplace.Application.Shopping;
using Marketplace.WebClient.Models;
using Marketplace.WebClient.Services;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

public sealed class AdminController(ShopApi api) : ChannelController(api)
{
    public Task<IActionResult> Reviews(bool hidden, CancellationToken ct, int page = 1) => Page(async () =>
    {
        ViewData["Hidden"] = hidden;
        return View(await Api.Get<ReviewPage>($"api/admin/reviews?hidden={hidden}&page={page}", ct));
    });

    [HttpPost]
    public async Task<IActionResult> ReviewStatus(Guid id, bool hidden, int page, CancellationToken ct)
    {
        try
        {
            await Api.Change(HttpMethod.Put, $"api/admin/reviews/{id}/status", new StatusInput(hidden ? "ACTIVE" : "HIDDEN"), ct);
            TempData["Notice"] = "Review status updated.";
        }
        catch (HttpRequestException e) { TempData["Notice"] = e.Message; }
        return RedirectToAction(nameof(Reviews), new { hidden, page });
    }

    public Task<IActionResult> Member(Guid id,CancellationToken ct) => Page(async () =>
        View(await Api.Get<Member>($"api/admin/users/{id}",ct)));

    public Task<IActionResult> Index(CancellationToken ct,string? q,string? status,string? auditAction,Guid? adminId,
        DateTime? from,DateTime? to,int logPage=1) => Page(async () =>
    {
        var grants = await Api.Get<string[]>("api/admin/permissions",ct);
        ViewData["Grants"]=grants;
        return View(new AdminPage(grants.Contains("reports") ? await Api.Get<Dashboard>("api/admin/dashboard",ct) : new(0,0,0,0,0),
            grants.Contains("shops") ? await Api.Get<List<NamedRow>>("api/admin/shops/pending",ct) : new(),
            grants.Contains("users") ? await Api.Get<List<NamedRow>>($"api/admin/users?q={Uri.EscapeDataString(q??"")}&status={Uri.EscapeDataString(status??"")}",ct) : new(),
            grants.Contains("products") ? await Api.Get<List<NamedRow>>("api/admin/products",ct) : new(),
            Api.HasRole("SUPER_ADMIN") ? await Api.Get<List<AuditEntry>>($"api/admin/audit-logs?action={Uri.EscapeDataString(auditAction??"")}&adminId={adminId}&from={from:yyyy-MM-dd}&to={to?.AddDays(1):yyyy-MM-dd}&page={logPage}",ct) : new()));
    });
    [ResponseCache(NoStore=true)]
    public Task<IActionResult> Application(Guid id,CancellationToken ct) => Page(async()=> View(await Api.Get<ShopInput>($"api/admin/shops/{id}/application",ct)));
    [HttpPost] public Task<IActionResult> Approve(Guid id,CancellationToken ct) =>
        Submit(HttpMethod.Put,$"api/admin/shops/{id}/approve",null,"Shop approved.",ct);
    [HttpPost] public Task<IActionResult> UserStatus(Guid id,string status,string reason,CancellationToken ct) =>
        Submit(HttpMethod.Put,$"api/admin/users/{id}/status",new StatusInput(status,reason),"Account updated.",ct);
    [HttpPost] public Task<IActionResult> Reject(Guid id,string reason,CancellationToken ct) =>
        Submit(HttpMethod.Put,$"api/admin/shops/{id}/reject",new StatusInput("REJECTED",reason),"Application rejected.",ct);
    [HttpPost] public Task<IActionResult> Moderate(Guid id,string status,string reason,CancellationToken ct) =>
        Submit(HttpMethod.Put,$"api/admin/products/{id}/status",new StatusInput(status,reason),"Moderation saved.",ct);
    [HttpPost] public Task<IActionResult> Hide(Guid id,CancellationToken ct) =>
        Submit(HttpMethod.Put,$"api/admin/products/{id}/status",new StatusInput("HIDDEN"),"Product hidden.",ct);
}
