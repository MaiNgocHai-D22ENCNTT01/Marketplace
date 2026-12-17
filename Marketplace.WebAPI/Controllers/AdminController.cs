using System.Text.Json;
using Marketplace.Application.Shopping;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

[ApiController, Authorize(Roles = "ADMIN,SUPER_ADMIN"), Route("api/admin")]
public sealed class AdminController(AppDbContext db,ApplicationCipher protection) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.Identity!.Name!);

    [HttpGet("permissions")]
    public async Task<string[]> Grants(CancellationToken ct) => User.IsInRole("SUPER_ADMIN") ? Permissions.All :
        await db.Database.SqlQuery<string>($"SELECT unnest(g.grants) AS \"Value\" FROM admin_members m JOIN admin_groups g ON g.name=m.group_name WHERE m.user_id={Actor}").ToArrayAsync(ct);

    [HttpGet("shops/pending")]
    public Task<List<NamedRow>> Pending(CancellationToken ct) => db.Shops.Where(s => s.Status == ShopStatus.PENDING)
        .OrderBy(s => s.CreatedAt).Select(s => new NamedRow(s.Id,s.Name,"PENDING")).ToListAsync(ct);

    [HttpGet("shops/{id:guid}/application"),ResponseCache(NoStore=true)]
    public async Task<ActionResult<ShopInput>> Application(Guid id,CancellationToken ct)
    {
        var data=await db.Database.SqlQuery<string>($"SELECT payload FROM shop_applications a JOIN shops s ON s.id=a.shop_id WHERE s.id={id} AND s.status='PENDING'").ToListAsync(ct);
        if(data.Count!=1) return NotFound();
        var form=JsonSerializer.Deserialize<ShopInput>(protection.Unprotect(id, data[0]))!;
        return form with {Bank="••••"+form.Bank![Math.Max(0,form.Bank!.Length-4)..]};
    }

    [HttpPut("shops/{shopId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid shopId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var shop = await db.Shops.AsNoTracking().SingleOrDefaultAsync(s => s.Id == shopId,ct);
        if (shop == null) return NotFound();
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE shop_applications IN SHARE ROW EXCLUSIVE MODE",ct);
        var duplicates=await db.Database.SqlQuery<int>($"""
            SELECT 1 FROM shop_applications a JOIN shop_applications b ON a.fingerprint=b.fingerprint
            JOIN shops s ON s.id=b.shop_id WHERE a.shop_id={shopId} AND b.shop_id<>a.shop_id AND s.status='ACTIVE'
            """).ToListAsync(ct);
        if(duplicates.Count!=0) return Conflict("Duplicate identity document on an active shop.");
        if (await db.Shops.Where(s => s.Id == shopId && s.Status == ShopStatus.PENDING)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ShopStatus.ACTIVE), ct) == 0)
            return Conflict("This shop is no longer awaiting approval.");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO roles (name) VALUES ('SELLER') ON CONFLICT (name) DO NOTHING", ct);
        var role = await db.Roles.SingleAsync(r => r.Name == RoleName.SELLER,ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO user_roles (user_id,role_id) VALUES ({shop.UserId},{role.Id}) ON CONFLICT DO NOTHING",ct);
        db.Notifications.Add(new() { UserId = shop.UserId, Title = "Shop approved", Content = "Sign in again to access your seller dashboard." });
        Log("APPROVE_SHOP","shops",shopId,"PENDING","ACTIVE");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPut("shops/{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, StatusInput input,CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Reason)) return BadRequest("Provide a reason.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Shops.Where(s => s.Id == id && s.Status == ShopStatus.PENDING)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, ShopStatus.REJECTED),ct) != 1) return Conflict();
        var owner = await db.Shops.Where(s => s.Id == id).Select(s => s.UserId).SingleAsync(ct);
        db.Notifications.Add(new() { UserId = owner, Title = "Shop registration rejected", Content = input.Reason });
        Log("REJECT_SHOP","shops",id,"PENDING","REJECTED",input.Reason);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("users/{id:guid}")]
    public async Task<ActionResult<Member>> MemberInfo(Guid id,CancellationToken ct)
    {
        var u=await db.Users.FindAsync([id],ct);
        if(u==null) return NotFound();
        var activity=await db.Database.SqlQuery<Device>($"""
            SELECT logged_at AS "Date",device AS "Agent" FROM login_events WHERE user_id={id} ORDER BY logged_at DESC LIMIT 20
            """).ToListAsync(ct);
        var orders=await db.Orders.Where(o=>o.OrderGroup.CustomerId==id).OrderByDescending(o=>o.CreatedAt)
            .Take(50).Select(o=>new NamedRow(o.Id,o.Shop.Name,o.OrderStatus.ToString())).ToListAsync(ct);
        return new Member(u.FullName,u.Email,u.Phone,activity,orders);
    }

    [HttpGet("users")]
    public Task<List<NamedRow>> Users(CancellationToken ct,string? q=null,string? status=null)
    {
        var users=db.Users.AsQueryable();
        if(!string.IsNullOrWhiteSpace(q)) users=users.Where(u=>u.Email.ToLower().Contains(q.ToLower()) ||
            u.FullName.ToLower().Contains(q.ToLower()) || (u.Phone!=null && u.Phone.Contains(q)));
        if(Enum.TryParse<UserStatus>(status,out var filter)) users=users.Where(u=>u.Status==filter);
        return users.OrderBy(u => u.Email)
        .Select(u => new NamedRow(u.Id,u.Email,u.Status.ToString())).ToListAsync(ct);
    }

    [HttpGet("products")]
    public Task<List<NamedRow>> Products(CancellationToken ct) => db.Products.OrderBy(p => p.Name)
        .Select(p => new NamedRow(p.Id,p.Name,p.Status.ToString())).ToListAsync(ct);

    [HttpPut("users/{userId:guid}/status")]
    public async Task<IActionResult> UserStatusChange(Guid userId, StatusInput input, CancellationToken ct)
    {
        if (input.Status is not ("ACTIVE" or "BANNED" or "INACTIVE")) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = (await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={userId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (user == null) return NotFound();
        if (userId == Actor ||
            await db.UserRoles.AnyAsync(r => r.UserId == userId && (r.Role.Name == RoleName.SUPER_ADMIN ||
                (r.Role.Name == RoleName.ADMIN && !User.IsInRole("SUPER_ADMIN"))),ct)) return Forbid();
        if (user.Status.ToString() == input.Status) return NoContent();
        Log("USER_STATUS","users",userId,user.Status.ToString(),input.Status,input.Reason);
        user.Status = Enum.Parse<UserStatus>(input.Status);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPut("products/{productId:guid}/status")]
    public async Task<IActionResult> ProductStatusChange(Guid productId, StatusInput input, CancellationToken ct)
    {
        if (input.Status is not ("BANNED" or "ACTIVE" or "HIDDEN")) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var product = (await db.Products.FromSqlInterpolated($"SELECT * FROM products WHERE id={productId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (product == null) return NotFound();
        if (product.Status.ToString() == input.Status) return NoContent();
        if (input.Status == "BANNED" && string.IsNullOrWhiteSpace(input.Reason)) return BadRequest("Provide a reason.");
        if (input.Status == "ACTIVE" && product.Status != ProductStatus.BANNED) return Conflict();
        if (product.Status == ProductStatus.DISCONTINUED) return Conflict("This product has been discontinued.");
        Log("PRODUCT_STATUS","products",productId,product.Status.ToString(),input.Status,input.Reason);
        product.Status = Enum.Parse<ProductStatus>(input.Status);
        var owner = await db.Shops.Where(s => s.Id == product.ShopId).Select(s => s.UserId).SingleAsync(ct);
        db.Notifications.Add(new() { UserId = owner, Title = "Product moderation", Content = $"{product.Name} · {input.Status} · {input.Reason}" });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private void Log(string action,string entity,Guid id,string previous,string current,string? reason = null) =>
        db.AuditLogs.Add(new AuditLog { AdminId = Actor, Action = action, TargetEntity = entity, TargetId = id,
            Details = JsonSerializer.Serialize(new { previous, current, reason, ip = HttpContext.Connection.RemoteIpAddress?.ToString() }) });

    [Authorize(Roles="SUPER_ADMIN"), HttpGet("audit-logs")]
    public Task<List<AuditEntry>> Logs(CancellationToken ct, string? action = null, Guid? adminId = null,
        DateTime? from = null, DateTime? to = null, int page = 1) => db.AuditLogs
        .Where(a => (action == null || a.Action == action) && (adminId == null || a.AdminId == adminId)
            && (from == null || a.Timestamp >= from) && (to == null || a.Timestamp < to))
        .OrderByDescending(a => a.Timestamp).ThenBy(a => a.Id).Skip((Math.Clamp(page,1,100000)-1)*100).Take(100)
        .Select(a => new AuditEntry(a.Timestamp,a.Admin.Email,a.Action,a.TargetEntity,a.TargetId,a.Details)).ToListAsync(ct);

    [HttpGet("dashboard")]
    public async Task<Dashboard> Stats(CancellationToken ct) => new(await db.Users.CountAsync(ct),await db.Shops.CountAsync(ct),
        await db.Products.CountAsync(ct),await db.Orders.CountAsync(ct),
        await db.Orders.Where(o => o.OrderStatus == OrderStatus.COMPLETED).SumAsync(o => o.TotalAmount,ct));
}
