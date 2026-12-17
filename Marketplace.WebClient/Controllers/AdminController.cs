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

    [HttpGet, ResponseCache(NoStore=true)]
    public Task<IActionResult> Index(CancellationToken ct, string? section, string? q, string? status,
        string? auditAction, Guid? adminId, DateTime? from, DateTime? to, int logPage=1, int page=1) => Page(async () =>
    {
        var grants = await Api.Get<string[]>("api/admin/permissions",ct);
        bool super = Api.HasRole("SUPER_ADMIN");
        section ??= Request.Query.ContainsKey("auditAction") ? "audit" :
            Request.Query.ContainsKey("q") ? "users" : "overview";
        if (section switch {
            "overview" => false,
            "audit" => !super,
            "users" or "shops" or "products" => !grants.Contains(section),
            _ => true
        }) return StatusCode(403);

        var model = new AdminPage { Grants=grants, Section=section, SuperAdmin=super };
        if (section=="overview")
        {
            if (model.Can("reports"))
            {
                model.Stats = await Api.Get<Dashboard>("api/admin/dashboard",ct);
                var today = DateTime.UtcNow.Date;
                try
                {
                    model.Trend = await Api.Get<List<Daily>>(
                        $"api/reports/admin?from={today.AddDays(-29):yyyy-MM-dd}&to={today:yyyy-MM-dd}",ct);
                }
                catch (HttpRequestException) { /* Keep management tools available without the chart. */ }
            }
            if (model.Can("shops"))
                model.PendingShops = (await Api.Get<List<NamedRow>>("api/admin/shops/pending",ct)).Count;
            if (model.Can("returns"))
                model.OpenReports = (await Api.Get<List<NamedRow>>("api/admin/returns/complaints",ct)).Count;
            if (super)
                model.Logs = (await Api.Get<List<AuditEntry>>("api/admin/audit-logs",ct)).Take(5).ToList();
        }
        else if (section=="audit")
        {
            model.PageNumber = Math.Clamp(logPage,1,100000);
            if (!ModelState.IsValid || from > to || to?.Date == DateTime.MaxValue.Date)
                ViewData["FilterError"]="Check the administrator ID and date range.";
            else
                model.Logs=await Api.Get<List<AuditEntry>>($"api/admin/audit-logs?action={Uri.EscapeDataString(auditAction??"")}&adminId={adminId}&from={from:yyyy-MM-dd}&to={to?.AddDays(1):yyyy-MM-dd}&page={model.PageNumber}",ct);
        }
        else
        {
            var path = section switch {
                "shops" => "api/admin/shops/pending",
                "users" => $"api/admin/users?q={Uri.EscapeDataString(q?.Trim()??"")}&status={Uri.EscapeDataString(status??"")}",
                _ => "api/admin/products"
            };
            var items = await Api.Get<List<NamedRow>>(path,ct);
            if (section!="users" && !string.IsNullOrWhiteSpace(q))
                items.RemoveAll(item => !item.Name.Contains(q.Trim(),StringComparison.OrdinalIgnoreCase));
            if (section=="products" && !string.IsNullOrEmpty(status))
                items.RemoveAll(item => item.Status != status);
            model.Total=items.Count;
            model.PageNumber=Math.Clamp(page,1,Math.Max(1,(items.Count+AdminPage.PageSize-1)/AdminPage.PageSize));
            model.Items=items.Skip((model.PageNumber-1)*AdminPage.PageSize).Take(AdminPage.PageSize).ToList();
        }
        return View(model);
    });

    private async Task<IActionResult> Decide(string section, string path, object? body, string message, CancellationToken ct)
    {
        try { await Api.Change(HttpMethod.Put,path,body,ct); TempData["Notice"]=message; }
        catch (HttpRequestException ex) { TempData["Notice"]=ex.Message; }
        return RedirectToAction(nameof(Index),new { section, q=Request.Query["q"].ToString(),
            status=Request.Query["filter"].ToString(),page=Request.Query["page"].ToString() });
    }

    [ResponseCache(NoStore=true)]
    public Task<IActionResult> Application(Guid id,CancellationToken ct) => Page(async()=> View(await Api.Get<ShopInput>($"api/admin/shops/{id}/application",ct)));
    [HttpPost] public Task<IActionResult> Approve(Guid id,CancellationToken ct) =>
        Decide("shops",$"api/admin/shops/{id}/approve",null,"Shop approved.",ct);
    [HttpPost] public Task<IActionResult> UserStatus(Guid id,string status,string reason,CancellationToken ct) =>
        Decide("users",$"api/admin/users/{id}/status",new StatusInput(status,reason),"Account updated.",ct);
    [HttpPost] public Task<IActionResult> Reject(Guid id,string reason,CancellationToken ct) =>
        Decide("shops",$"api/admin/shops/{id}/reject",new StatusInput("REJECTED",reason),"Application rejected.",ct);
    [HttpPost] public Task<IActionResult> Moderate(Guid id,string status,string reason,CancellationToken ct) =>
        Decide("products",$"api/admin/products/{id}/status",new StatusInput(status,reason),"Moderation saved.",ct);
    [HttpPost] public Task<IActionResult> Hide(Guid id,CancellationToken ct) =>
        Decide("products",$"api/admin/products/{id}/status",new StatusInput("HIDDEN"),"Product hidden.",ct);
}
