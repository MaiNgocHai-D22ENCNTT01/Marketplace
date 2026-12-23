using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

[AllowAnonymous, ApiController, Route("api/payments/vnpay"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VnPayController(VnPay gateway, AppDbContext db, ILogger<VnPayController> log) : ControllerBase
{
    [HttpGet("ipn")]
    public async Task<IActionResult> Notify(CancellationToken ct)
    {
        var result = gateway.Verify(Request.Query);
        var code = "97";
        if (result != null)
        {
            code = await new OnlinePayments(db).Settle(result.Group, result.Amount, result.Transaction, result.Success, ct);
            if (result.Success && code != "00")
                log.LogWarning("Check VNPAY transaction {Transaction} for group {Group}, response {Code}",
                    result.Transaction, result.Group, code);
        }
        var message = code switch { "00" => "Confirm Success", "01" => "Order not found",
            "02" => "Order already confirmed", "04" => "Invalid amount", _ => "Invalid signature" };
        return new JsonResult(new { RspCode = code, Message = message }, new System.Text.Json.JsonSerializerOptions());
    }

    [HttpGet("return")]
    public async Task<IActionResult> Return(CancellationToken ct)
    {
        var result = gateway.Verify(Request.Query);
        if (result == null) return Ok(new { state = "invalid" });
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p =>
            p.OrderGroupId == result.Group && p.PaymentMethod == PaymentMethod.VNPAY, ct);
        if (payment == null || payment.Amount * 100 != result.Amount) return Ok(new { state = "invalid" });
        return Ok(new { state = payment.PaymentStatus == PaymentStatus.UNPAID && !result.Success
            ? "interrupted" : payment.PaymentStatus.ToString() });
    }
}
