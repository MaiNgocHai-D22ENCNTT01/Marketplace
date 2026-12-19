using Marketplace.Application.Shopping;
using Marketplace.WebClient.Services;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.WebClient.Controllers;

public sealed class OperationsController(ShopApi api) : ChannelController(api)
{
    public Task<IActionResult> Index(string scope,CancellationToken ct) => Page(async ()=>{
        ViewBag.Scope=scope;
        return scope switch {
            "seller" => View("Seller", (await Api.Get<ShopProfile>("api/seller/profile",ct),await Api.Get<List<Coupon>>("api/seller/vouchers",ct))),
            "categories" => View("Categories",await Api.Get<List<CategoryRow>>("api/admin/categories",ct)),
            "settings" => View("Settings",await Api.Get<Rules>("api/admin/settings",ct)),
            "access" when Api.HasRole("SUPER_ADMIN") => View("Access",
                (await Api.Get<List<AdminAccount>>("api/admin/access",ct),await Api.Get<List<Department>>("api/admin/groups",ct))),
            "access" => StatusCode(403),
            _ => View("Inbox",await Api.Get<List<Alert>>("api/notifications",ct))
        };
    });

    public Task<IActionResult> Returns(string scope,CancellationToken ct) => Page(async ()=>{
        if(scope is not ("buyer" or "seller" or "admin")) return BadRequest();
        ViewBag.Scope=scope;
        if(scope=="admin") ViewBag.Complaints=await Api.Get<List<NamedRow>>("api/admin/returns/complaints",ct);
        return View(await Api.Get<List<Ticket>>($"api/returns/{scope}",ct));
    });

    public Task<IActionResult> Report(string scope,DateTime? from,DateTime? to,CancellationToken ct,bool excel=false) => Page(async ()=>{
        if(scope is not ("admin" or "seller")) return BadRequest();
        var start=(from??DateTime.UtcNow.AddDays(-6)).ToString("yyyy-MM-dd");
        var end=(to??DateTime.UtcNow).ToString("yyyy-MM-dd");
        ViewBag.From=start;
        ViewBag.To=end;
        ViewBag.Scope=scope;
        var rows=await Api.Get<List<Daily>>($"api/reports/{scope}?from={start}&to={end}",ct);
        if(excel) return File(SalesWorkbook.Export(rows,scope=="admin"),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"Sales_{start}_{end}.xlsx");
        return View(rows);
    });

    private async Task<IActionResult> Save(string path,object input,string scope,CancellationToken ct)
    {
        try { await Api.Change(HttpMethod.Post,"api/"+path,input,ct); TempData["Notice"]="Saved."; }
        catch(HttpRequestException e) { TempData["Notice"]=e.Message; }
        if(scope=="tracking") return RedirectToAction("Index","Seller");
        return RedirectToAction(scope.StartsWith("returns-") ? "Returns" : "Index",new {scope=scope.Replace("returns-","")});
    }

    [HttpPost] public Task<IActionResult> Stop(string code,CancellationToken ct) => Save("seller/vouchers/stop",new StatusInput(code),"seller",ct);
    [HttpPost] public Task<IActionResult> Complaint(Guid id,string reason,CancellationToken ct) => Save($"complaints/{id}",new StatusInput("OPEN",reason),"inbox",ct);
    [HttpPost] public Task<IActionResult> Resolve(Guid id,string reason,CancellationToken ct) => Save($"admin/returns/complaints/{id}",new StatusInput("RESOLVED",reason),"returns-admin",ct);
    [HttpPost] public Task<IActionResult> Read(Guid id,CancellationToken ct) => Save($"notifications/{id}",new {},"inbox",ct);
    [HttpPost] public Task<IActionResult> Profile(ShopProfile input,CancellationToken ct) => Save("seller/profile",input,"seller",ct);
    [HttpPost] public Task<IActionResult> Voucher(Coupon input,CancellationToken ct) => Save("seller/vouchers",input,"seller",ct);
    [HttpPost] public Task<IActionResult> Tracking(Guid id,string code,CancellationToken ct) => Save($"seller/tracking/{id}",new StatusInput(code),"tracking",ct);
    [HttpPost] public Task<IActionResult> Category(CategoryRow input,CancellationToken ct) => Save("admin/categories",input,"categories",ct);
    [HttpPost] public Task<IActionResult> Delete(Guid id,CancellationToken ct) => Save($"admin/categories/{id}/delete",new {},"categories",ct);
    [HttpPost] public Task<IActionResult> Settings(Rules input,CancellationToken ct) => Save("admin/settings",input,"settings",ct);
    [HttpPost]
    public Task<IActionResult> Assign(string email,string? groupName,string[] grants,CancellationToken ct) =>
        Save("admin/access",new Access(email,groupName,groupName==null ? grants : null),"access",ct);

    [HttpPost]
    public async Task<IActionResult> Revoke(Guid id,CancellationToken ct)
    {
        try {
            await Api.Change(HttpMethod.Delete,$"api/admin/access/{id}",null,ct);
            TempData["Notice"]="Admin access revoked. Other account roles are unchanged.";
        }
        catch(HttpRequestException e) { TempData["Notice"]=e.Message; }
        return RedirectToAction(nameof(Index),new {scope="access"});
    }
    [HttpPost] public Task<IActionResult> Group(string name,string[] grants,CancellationToken ct) => Save("admin/groups",new Department(name,grants),"access",ct);
    [HttpPost] public Task<IActionResult> Decide(Guid id,string scope,Decision input,CancellationToken ct) =>
        scope is "admin" or "seller" && ModelState.IsValid ? Save($"{scope}/returns/{id}",input,"returns-"+scope,ct) : Task.FromResult<IActionResult>(BadRequest());

    [HttpPost,RequestSizeLimit(6000000)]
    public async Task<IActionResult> Open(Guid id,string reason,IFormFile? image,CancellationToken ct)
    {
        if(image==null || image.Length>205000 || image.ContentType is not ("image/jpeg" or "image/png"))
        {
            TempData["Notice"]="Choose a JPEG or PNG up to 200 KB.";
            return RedirectToAction("Index","Orders");
        }
        using var stream=new MemoryStream();
        await image.CopyToAsync(stream,ct);
        return await Save($"returns/{id}",new StatusInput("data:"+image.ContentType+";base64,"+Convert.ToBase64String(stream.ToArray()),reason),"returns-buyer",ct);
    }
}
