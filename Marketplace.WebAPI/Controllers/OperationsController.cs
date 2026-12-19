using System.Text.Json;
using Marketplace.Application.Shopping;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

[ApiController, Authorize, Route("api")]
public sealed class OperationsController(AppDbContext db) : ControllerBase
{
    const string Admin = "ADMIN,SUPER_ADMIN";
    private Guid Actor => Guid.Parse(User.Identity!.Name!);
    private IQueryable<Shop> Mine => db.Shops.Where(s => s.UserId == Actor && s.Status == ShopStatus.ACTIVE);
    private void Audit(string action, Guid? id, object details) => db.AuditLogs.Add(new() {
        AdminId=Actor, Action=action, TargetEntity=action, TargetId=id, Details=JsonSerializer.Serialize(details) });
    private void Notify(Guid user,string title,string content) => db.Notifications.Add(new() {
        UserId=user,Title=title,Content=content,Type=NotificationType.DISPUTE });

    [HttpGet("notifications")]
    public Task<List<Alert>> Inbox(CancellationToken ct) => db.Notifications.Where(n => n.UserId == Actor)
        .OrderByDescending(n => n.CreatedAt).Take(100).Select(n => new Alert(n.Id,n.Title,n.Content,n.Type.ToString(),n.IsRead)).ToListAsync(ct);

    [HttpPost("notifications/{id:guid}")]
    public async Task<IActionResult> Read(Guid id,CancellationToken ct) =>
        await db.Notifications.Where(n => n.Id == id && n.UserId == Actor).ExecuteUpdateAsync(u => u.SetProperty(n => n.IsRead,true),ct)==1 ? NoContent() : NotFound();

    [Authorize(Roles="SELLER"), HttpPost("seller/tracking/{id:guid}")]
    public async Task<IActionResult> Track(Guid id,StatusInput input,CancellationToken ct)
    {
        if (input.Status.Length > 100) return BadRequest();
        return await db.Orders.Where(o => o.Id == id && Mine.Any(s => s.Id == o.ShopId) &&
            (o.OrderStatus == OrderStatus.CONFIRMED || o.OrderStatus == OrderStatus.READY_FOR_PICKUP || o.OrderStatus == OrderStatus.SHIPPING))
            .ExecuteUpdateAsync(x => x.SetProperty(o => EF.Property<string>(o,"tracking"),input.Status.Trim()),ct)==1 ? NoContent() : NotFound();
    }

    [Authorize(Roles="SELLER"), HttpGet("seller/profile")]
    public Task<ShopProfile?> Profile(CancellationToken ct) => Mine.Select(s => new ShopProfile(s.Name,s.Description,s.Logo,EF.Property<string>(s,"banner"))).SingleOrDefaultAsync(ct);

    [Authorize(Roles="SELLER"), HttpPost("seller/profile")]
    public async Task<IActionResult> Profile(ShopProfile input,CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 150 || input.Description?.Length > 2000 ||
            new[]{input.Logo,input.Banner}.Any(x => x != null && (x.Length>255 || !Uri.TryCreate(x,UriKind.Absolute,out var uri) || uri.Scheme!="https"))) return BadRequest("Use HTTPS image URLs.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM shops WHERE user_id={Actor} FOR UPDATE",ct);
        var shop = await Mine.SingleOrDefaultAsync(ct);
        if (shop == null) return Forbid();
        if (shop.Name != input.Name.Trim())
        {
            var changed = db.Entry(shop).Property<DateTime?>("renamed_at");
            if (changed.CurrentValue > DateTime.UtcNow.AddDays(-30)) return Conflict("Shop names can change once every 30 days.");
            changed.CurrentValue=DateTime.UtcNow;
            shop.Name=input.Name.Trim();
        }
        shop.Description=input.Description;
        shop.Logo=input.Logo;
        db.Entry(shop).Property<string?>("banner").CurrentValue=input.Banner;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="SELLER"), HttpGet("seller/vouchers")]
    public Task<List<Coupon>> Vouchers(CancellationToken ct) => db.Vouchers.Where(v => Mine.Any(s => s.Id == v.ShopId))
        .OrderByDescending(v => v.EndDate).Select(v => new Coupon(v.Code,v.DiscountValue,v.MinOrderValue,v.UsageLimit,v.StartDate,v.EndDate,v.DiscountType==DiscountType.PERCENTAGE)).ToListAsync(ct);

    [Authorize(Roles="SELLER"), HttpPost("seller/vouchers")]
    public async Task<IActionResult> Voucher(Coupon c,CancellationToken ct)
    {
        var shop=await Mine.SingleOrDefaultAsync(ct);
        if(shop==null) return Forbid();
        if (string.IsNullOrWhiteSpace(c.Code) || c.Code.Length>50 || c.Value<.01m || c.Value>9999999999m || c.Minimum<0 ||
            c.Minimum>9999999999m || c.Uses<1 || c.End<=c.Start || c.End<=DateTime.UtcNow || (c.Percent && c.Value>90))
            return BadRequest("Check voucher dates, amount and usage limit. Maximum discount is 90%.");
        db.Vouchers.Add(new() { ShopId=shop.Id, Code=c.Code.Trim().ToUpperInvariant(), DiscountValue=c.Value, MinOrderValue=c.Minimum,
            UsageLimit=c.Uses, DiscountType=c.Percent?DiscountType.PERCENTAGE:DiscountType.FIXED_AMOUNT,
            StartDate=DateTime.SpecifyKind(c.Start,DateTimeKind.Unspecified),EndDate=DateTime.SpecifyKind(c.End,DateTimeKind.Unspecified) });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="SELLER"), HttpPost("seller/vouchers/stop")]
    public async Task<IActionResult> Stop(StatusInput input,CancellationToken ct) =>
        await db.Vouchers.Where(v=>v.Code==input.Status && Mine.Any(s=>s.Id==v.ShopId))
            .ExecuteUpdateAsync(x=>x.SetProperty(v=>v.Status,VoucherStatus.INACTIVE).SetProperty(v=>v.UsageLimit,0),ct)==1 ? NoContent():NotFound();

    [Authorize(Roles="CUSTOMER"), HttpPost("complaints/{id:guid}")]
    public async Task<IActionResult> ReportShop(Guid id,StatusInput input,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(input.Reason) || !await db.Shops.AnyAsync(s=>s.Id==id && s.UserId!=Actor,ct)) return BadRequest();
        db.Complaints.Add(new() { SenderId=Actor,TargetShopId=id,Content=input.Reason });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [Authorize(Roles=Admin),HttpGet("admin/returns/complaints")]
    public Task<List<NamedRow>> Complaints(CancellationToken ct) => db.Complaints.Where(c=>c.Status==ComplaintStatus.OPEN)
        .Select(c=>new NamedRow(c.Id,c.TargetShop.Name,c.Content)).ToListAsync(ct);

    [Authorize(Roles=Admin),HttpPost("admin/returns/complaints/{id:guid}")]
    public async Task<IActionResult> ResolveComplaint(Guid id,StatusInput input,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(input.Reason)) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await db.Complaints.Where(c=>c.Id==id && c.Status==ComplaintStatus.OPEN)
            .ExecuteUpdateAsync(s=>s.SetProperty(c=>c.ResolutionNote,input.Reason).SetProperty(c=>c.Status,ComplaintStatus.RESOLVED),ct)!=1) return Conflict();
        Notify(await db.Complaints.Where(c=>c.Id==id).Select(c=>c.SenderId).SingleAsync(ct),"Report resolved",input.Reason);
        Audit("RESOLVE_COMPLAINT",id,input);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="CUSTOMER"), HttpPost("returns/{id:guid}")]
    public async Task<IActionResult> Open(Guid id,StatusInput input,CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Reason) || !Evidence(input.Status)) return BadRequest("Include a reason and JPEG or PNG evidence.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var order = await db.Orders.FromSqlInterpolated($"SELECT * FROM orders WHERE id={id} FOR UPDATE")
            .Include(o => o.Shop).SingleOrDefaultAsync(o => o.OrderGroup.CustomerId==Actor,ct);
        if(order==null) return NotFound();
        var delivered=db.Entry(order).Property<DateTime?>("delivered_at").CurrentValue;
        if (order.OrderStatus != OrderStatus.DELIVERED || delivered==null ||
            delivered.Value.AddDays(db.Entry(order).Property<int>("return_days").CurrentValue)<DateTime.UtcNow ||
            await db.ReturnRefundRequests.AnyAsync(r => r.OrderId==id,ct)) return Conflict("Order ineligible or return window closed.");
        order.OrderStatus=OrderStatus.RETURN_REQUESTED;
        db.ReturnRefundRequests.Add(new() { OrderId=id,CustomerId=Actor,Reason=input.Reason,EvidenceImages=JsonSerializer.Serialize(new[]{input.Status}) });
        Notify(order.Shop.UserId,"Return requested",id.ToString());
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private static bool Evidence(string image) => image.Length<=275000 && Photo.Valid(image);

    [HttpGet("returns/{scope}")]
    public async Task<ActionResult<List<Ticket>>> Tickets(string scope,CancellationToken ct)
    {
        var rows=db.ReturnRefundRequests.AsNoTracking();
        if(scope=="buyer") rows=rows.Where(r => r.CustomerId==Actor);
        else if(scope=="seller" && User.IsInRole("SELLER")) rows=rows.Where(r => Mine.Any(s => s.Id==r.Order.ShopId));
        else if(scope=="admin" && (User.IsInRole("ADMIN") || User.IsInRole("SUPER_ADMIN")))
            rows=rows.Where(r => r.Status==ReturnRefundRequestStatus.DISPUTED || r.Status==ReturnRefundRequestStatus.RESOLVED);
        else return Forbid();
        var list=await rows.Include(r=>r.Order).OrderByDescending(r=>r.CreatedAt).Take(30).ToListAsync(ct);
        return list.Select(r=>new Ticket(r.Id,r.OrderId,r.Reason,JsonSerializer.Deserialize<string[]>(r.EvidenceImages)?.FirstOrDefault()??"",
            r.Status.ToString(),r.Order.TotalAmount,r.RefundAmount,r.AdminNote)).ToList();
    }

    [Authorize(Roles="SELLER"), HttpPost("seller/returns/{id:guid}")]
    public Task<IActionResult> Respond(Guid id,Decision input,CancellationToken ct) => Decide(id,input,false,ct);
    [Authorize(Roles=Admin), HttpPost("admin/returns/{id:guid}")]
    public Task<IActionResult> Resolve(Guid id,Decision input,CancellationToken ct) => Decide(id,input,true,ct);

    private async Task<IActionResult> Decide(Guid id,Decision input,bool admin,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(input.Note) || input.Note.Length>1000) return BadRequest("Explain your decision.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await db.ReturnRefundRequests.FromSqlInterpolated($"SELECT * FROM return_refund_requests WHERE id={id} FOR UPDATE")
            .Include(r=>r.Order.Shop).SingleOrDefaultAsync(ct);
        if(row==null || (!admin && (row.Order.Shop.UserId!=Actor || row.Order.Shop.Status!=ShopStatus.ACTIVE))) return NotFound();
        if(row.Status!=(admin?ReturnRefundRequestStatus.DISPUTED:ReturnRefundRequestStatus.PENDING)) return Conflict();
        if(input.Amount<0 || input.Amount>row.Order.TotalAmount || (!admin && input.Amount!=0 && input.Amount!=row.Order.TotalAmount))
            return BadRequest("Invalid refund amount.");
        row.AdminNote=admin ? $"{row.AdminNote} | Admin: {input.Note}" : input.Note;
        row.RefundAmount=input.Amount;
        if(!admin && input.Amount==0) row.Status=ReturnRefundRequestStatus.DISPUTED;
        else
        {
            row.Status=admin?ReturnRefundRequestStatus.RESOLVED:ReturnRefundRequestStatus.APPROVED;
            row.Order.OrderStatus=input.Amount>0?OrderStatus.RETURNED:OrderStatus.COMPLETED;
        }
        if(admin) Audit("RESOLVE_RETURN",id,input);
        var msg=$"{row.Status} · {row.RefundAmount:N0} VND · {input.Note}";
        Notify(row.CustomerId,"Return decision",msg);
        Notify(row.Order.Shop.UserId,"Return decision",msg);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles=Admin),HttpGet("admin/categories")]
    public Task<List<CategoryRow>> Categories(CancellationToken ct) => db.Categories.OrderBy(c=>c.Name)
        .Select(c=>new CategoryRow(c.Id,c.Name,c.Slug,c.ParentId,EF.Property<string>(c,"required_attributes"))).ToListAsync(ct);

    [Authorize(Roles=Admin),HttpPost("admin/categories")]
    public async Task<IActionResult> SaveCategory(CategoryRow input,CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length>255 || string.IsNullOrWhiteSpace(input.Slug) ||
            input.Slug.Length>255 || input.Attributes?.Length>500) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE categories IN SHARE ROW EXCLUSIVE MODE",ct);
        var nodes=await db.Categories.ToDictionaryAsync(c=>c.Id,ct);
        var seen=new HashSet<Guid>{input.Id};
        for(var parent=input.ParentId; parent.HasValue;)
        {
            if(!seen.Add(parent.Value) || !nodes.TryGetValue(parent.Value,out var p)) return Conflict("Invalid parent or category cycle.");
            parent=p.ParentId;
        }
        if(!nodes.TryGetValue(input.Id,out var node))
        {
            if(input.Id!=Guid.Empty) return NotFound();
            node=new Category{ Id=Guid.NewGuid() };
            db.Categories.Add(node);
        }
        node.Name=input.Name.Trim();
        node.Slug=input.Slug.Trim();
        node.ParentId=input.ParentId;
        db.Entry(node).Property<string>("required_attributes").CurrentValue=input.Attributes??"";
        Audit("SAVE_CATEGORY",node.Id,input);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles=Admin),HttpPost("admin/categories/{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var category=await db.Categories.FromSqlInterpolated($"SELECT * FROM categories WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct);
        if(category==null) return NotFound();
        if(await db.Products.AnyAsync(p=>p.CategoryId==id,ct) || await db.Categories.AnyAsync(c=>c.ParentId==id,ct))
            return Conflict("Move products and children first.");
        db.Categories.Remove(category);
        Audit("DELETE_CATEGORY",id,new {category.Name});
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="SUPER_ADMIN"),HttpGet("admin/settings")]
    public Task<Rules> Settings(CancellationToken ct) => db.Database.SqlQueryRaw<Rules>("""SELECT fee AS "Fee", return_days AS "ReturnDays", confirm_days AS "ConfirmDays",receipt_days AS "ReceiptDays" FROM market_settings""").SingleAsync(ct);

    [Authorize(Roles="SUPER_ADMIN"),HttpPost("admin/settings")]
    public async Task<IActionResult> SaveRules(Rules input,CancellationToken ct)
    {
        if(input.Fee is <0 or >100 || input.ReturnDays is <1 or >90 || input.ConfirmDays is <1 or >30 || input.ReceiptDays is <1 or >30) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var previous=await Settings(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE market_settings SET fee={input.Fee},return_days={input.ReturnDays},confirm_days={input.ConfirmDays},receipt_days={input.ReceiptDays}",ct);
        Audit("SETTINGS",null,new {previous,current=input});
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="SUPER_ADMIN"),HttpGet("admin/groups")]
    public Task<List<Department>> Groups(CancellationToken ct) => db.Database.SqlQueryRaw<Department>("""SELECT name AS "Name",grants AS "Grants" FROM admin_groups""").ToListAsync(ct);

    [Authorize(Roles="SUPER_ADMIN"),HttpPost("admin/groups")]
    public async Task<IActionResult> SaveGroup(Department input,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(input.Name) || input.Name.Length>100 || input.Name.Trim().ToUpperInvariant()=="SUPER_ADMIN" ||
            input.Grants.Any(g=>!Permissions.All.Contains(g))) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO admin_groups(name,grants) VALUES ({input.Name.Trim()},{input.Grants}) ON CONFLICT(name) DO UPDATE SET grants=excluded.grants",ct);
        Audit("ADMIN_GROUP",null,input);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="SUPER_ADMIN"),HttpGet("admin/access"),ResponseCache(NoStore=true)]
    public Task<List<AdminAccount>> Administrators(CancellationToken ct) =>
        db.Database.SqlQueryRaw<AdminAccount>("""
            SELECT u.id AS "Id", u.full_name AS "Name", u.email AS "Email", u.status AS "Status",
                   p.group_name AS "GroupName", COALESCE(p.grants, ARRAY[]::text[]) AS "Grants"
            FROM users u JOIN user_roles ur ON ur.user_id=u.id JOIN roles r ON r.id=ur.role_id
            LEFT JOIN admin_permissions p ON p.user_id=u.id
            WHERE r.name='ADMIN' AND NOT EXISTS (
                SELECT 1 FROM user_roles x JOIN roles y ON y.id=x.role_id
                WHERE x.user_id=u.id AND y.name='SUPER_ADMIN')
            ORDER BY u.email
            """).ToListAsync(ct);

    private Task<bool> Protected(Guid id,CancellationToken ct) =>
        db.UserRoles.AnyAsync(r=>r.UserId==id && r.Role.Name==RoleName.SUPER_ADMIN,ct);

    [Authorize(Roles="SUPER_ADMIN"),HttpPost("admin/access")]
    public async Task<IActionResult> Assign(Access input,CancellationToken ct)
    {
        var group=input.GroupName?.Trim();
        var grants=input.Grants?.Distinct().ToArray();
        if (string.IsNullOrWhiteSpace(input.Email) || (group==null)==(grants==null) ||
            grants?.Any(g=>!Permissions.All.Contains(g))==true)
            return BadRequest("Choose one group or a valid set of individual permissions.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var email=input.Email.Trim().ToLowerInvariant();
        var user=(await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE email={email} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if(user==null || user.Status!=UserStatus.ACTIVE || user.Id==Actor || await Protected(user.Id,ct))
            return BadRequest("Choose an active registered account other than a super admin.");
        if(group!=null && !await db.Database.SqlQuery<int>($"SELECT 1 AS \"Value\" FROM admin_groups WHERE name={group}").AnyAsync(ct))
            return BadRequest("Select an existing group.");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO roles(name) VALUES ('ADMIN') ON CONFLICT DO NOTHING",ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO user_roles(user_id,role_id) SELECT {user.Id},id FROM roles WHERE name='ADMIN' ON CONFLICT DO NOTHING",ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO admin_members(user_id,group_name,grants) VALUES ({user.Id},{group},{grants})
            ON CONFLICT(user_id) DO UPDATE SET group_name=excluded.group_name, grants=excluded.grants
            """,ct);
        Audit("ASSIGN_ADMIN",user.Id,new Access(email,group,grants));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="SUPER_ADMIN"),HttpDelete("admin/access/{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var user=(await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if(user==null) return NotFound();
        if(id==Actor || await Protected(id,ct)) return Forbid();
        if(await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM user_roles WHERE user_id={id} AND role_id=(SELECT id FROM roles WHERE name='ADMIN')",ct)==0)
            return NotFound();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM admin_members WHERE user_id={id}",ct);
        Audit("REVOKE_ADMIN",id,new {user.Email});
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles="SELLER,ADMIN,SUPER_ADMIN"),HttpGet("reports/{scope}")]
    public async Task<ActionResult<List<Daily>>> Report(string scope,DateTime from,DateTime to,CancellationToken ct)
    {
        if(to.Date<from.Date || (to.Date-from.Date).Days>=365 || to.Year>=9999) return BadRequest("Choose 1–365 days.");
        var start=DateTime.SpecifyKind(from.Date,DateTimeKind.Unspecified);
        var end=DateTime.SpecifyKind(to.Date.AddDays(1),DateTimeKind.Unspecified);
        bool global=scope=="admin";
        if(global ? !(User.IsInRole("ADMIN") || User.IsInRole("SUPER_ADMIN")) : !User.IsInRole("SELLER")) return Forbid();
        var orders=db.Orders.Where(o=>o.CreatedAt>=start && o.CreatedAt<end);
        var visits=db.UserInteractionLogs.Where(l=>l.ActionType==ActionType.VIEW && l.Timestamp>=start && l.Timestamp<end);
        if(!global)
        {
            orders=orders.Where(o=>Mine.Any(s=>s.Id==o.ShopId));
            visits=visits.Where(l=>Mine.Any(s=>s.Id==l.Product.ShopId));
        }
        // Count units separately so a multi-item order contributes its total only once.
        var completed = orders.Where(o => o.OrderStatus == OrderStatus.COMPLETED);
        var units = await db.OrderItems.Where(i => completed.Any(o => o.Id == i.OrderId))
            .GroupBy(i => i.Order.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Quantity = g.Sum(i => (long)i.Quantity) })
            .ToDictionaryAsync(x => x.Day, x => x.Quantity, ct);
        var stats=await orders.GroupBy(o=>o.CreatedAt.Date).Select(g=>new { Day=g.Key,Count=g.Count(),
            Revenue=g.Sum(o=>o.OrderStatus==OrderStatus.COMPLETED?o.TotalAmount:0),
            Fees=g.Sum(o=>o.OrderStatus==OrderStatus.COMPLETED?(o.TotalAmount-o.ShippingFee)*EF.Property<decimal>(o,"fee_rate")/100:0) }).ToDictionaryAsync(x=>x.Day,ct);
        var users=await db.Users.Where(u=>global && u.CreatedAt>=start && u.CreatedAt<end).GroupBy(u=>u.CreatedAt.Date)
            .Select(g=>new {Day=g.Key,N=g.Count()}).ToDictionaryAsync(x=>x.Day,x=>x.N,ct);
        var views=await visits.GroupBy(l=>l.Timestamp.Date).Select(g=>new {Day=g.Key,N=g.Count()}).ToDictionaryAsync(x=>x.Day,x=>x.N,ct);
        return Enumerable.Range(0,(end-start).Days).Select(i=>{
            var day=start.AddDays(i);
            var s=stats.GetValueOrDefault(day);
            return new Daily(day,s?.Count??0,s?.Revenue??0,s?.Fees??0,users.GetValueOrDefault(day),views.GetValueOrDefault(day),units.GetValueOrDefault(day));
        }).ToList();
    }
}
