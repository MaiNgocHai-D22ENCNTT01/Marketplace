using Marketplace.Application.Shopping;
using System.Text.Json;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

[ApiController, Authorize(Roles = "CUSTOMER")]
public sealed class AfterSalesController(AppDbContext db, OrderOperations orders,ApplicationCipher protection) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.Identity!.Name!);

    [HttpPut("api/orders/{orderId:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid orderId, CancellationToken ct,[FromQuery] string? reason=null) =>
        Change(orderId, OrderStatus.CANCELLED, ct,reason is {Length:<=500}?reason:null);

    [HttpPut("api/orders/{orderId:guid}/confirm-delivery")]
    public Task<IActionResult> Confirm(Guid orderId, CancellationToken ct) => Change(orderId, OrderStatus.COMPLETED, ct);

    private async Task<IActionResult> Change(Guid id, OrderStatus status, CancellationToken ct,string? reason=null) =>
        await orders.Transition(Actor, id, status, false, ct,reason) ? NoContent() : NotFound();

    [HttpPost("api/seller/register-shop")]
    public async Task<IActionResult> Register(ShopInput input, CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM users WHERE id={Actor} FOR UPDATE",ct);
        var shop = new Shop { UserId = Actor, Name = input.Name.Trim(), Description = input.Description };
        var previous = await db.Shops.SingleOrDefaultAsync(s => s.UserId == Actor,ct);
        if (previous == null) db.Shops.Add(shop);
        else
        {
            if (previous.Status != ShopStatus.REJECTED) return Conflict("You already have a shop or pending application.");
            shop = previous;
            shop.Name = input.Name.Trim();
            shop.Description = input.Description;
            shop.Status = ShopStatus.PENDING;
        }
        if(!input.Accepted || input.BusinessType is not ("Individual" or "Company") ||
            string.IsNullOrWhiteSpace(input.Warehouse) || string.IsNullOrWhiteSpace(input.Bank) ||
            string.IsNullOrWhiteSpace(input.DocumentNumber) || input.DocumentNumber.Length>50 ||
            input.Warehouse.Length>500 || input.Bank.Length>300 || !Photo.Valid(input.Document??""))
            return BadRequest("Complete all fields and attach a valid document.");
        var normalized=new string(input.DocumentNumber.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if(normalized.Length<6) return BadRequest("Invalid document number.");
        var fingerprint=Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Jwt:Key"]??"local-development"),
            System.Text.Encoding.UTF8.GetBytes(normalized)));
        var payload=protection.Protect(shop.Id, JsonSerializer.Serialize(input));
        await db.SaveChangesAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO shop_applications(shop_id,fingerprint,payload) VALUES ({shop.Id},{fingerprint},{payload}) ON CONFLICT(shop_id) DO UPDATE SET fingerprint=excluded.fingerprint,payload=excluded.payload",ct);
        await tx.CommitAsync(ct);
        return StatusCode(201, new { shop.Id, Status = shop.Status.ToString() });
    }
}
