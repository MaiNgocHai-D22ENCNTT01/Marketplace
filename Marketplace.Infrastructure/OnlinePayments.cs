using System.Text.Json;
using Marketplace.Application.Shopping;
using Marketplace.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure;

public sealed class OnlinePayments(AppDbContext db)
{
    // IPN retries and the expiry worker compete for the same payment lock.
    public async Task<string> Settle(Guid group, long? amount, string? transaction, bool paid, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = (await db.Payments.FromSqlInterpolated(
            $"SELECT * FROM payments WHERE order_group_id={group} AND payment_method='VNPAY' FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (payment == null) return "01";
        if (amount.HasValue && payment.Amount * 100 != amount.Value) return "04";
        if (payment.PaymentStatus != PaymentStatus.UNPAID) return "02";
        var orders = await db.Orders.Where(o => o.OrderGroupId == group)
            .Include(o => o.OrderItems).ToListAsync(ct);
        if (orders.Count == 0 || orders.Any(o => o.OrderStatus != OrderStatus.PENDING)) return "02";
        db.Attach(payment);
        payment.TransactionCode = transaction;
        payment.PaymentStatus = paid ? PaymentStatus.PAID : PaymentStatus.FAILED;
        if (paid)
        {
            payment.PaidAt = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
            var buyer = await db.OrderGroups.Where(g => g.Id == group).Select(g => g.CustomerId).SingleAsync(ct);
            var products = await db.OrderItems.Where(i => i.Order.OrderGroupId == group)
                .Select(i => i.Variant.ProductId).Distinct().ToListAsync(ct);
            foreach (var id in products)
                db.UserInteractionLogs.Add(new() { UserId = buyer, ProductId = id, ActionType = ActionType.PURCHASE });
            var sellers = await db.Orders.Where(o => o.OrderGroupId == group)
                .Select(o => o.Shop.UserId).Distinct().ToListAsync(ct);
            foreach (var id in sellers)
                db.Notifications.Add(new() { UserId = id, Title = "New paid order",
                    Content = "VNPAY payment confirmed. Check your seller dashboard.", Type = NotificationType.ORDER });
        }
        else
        {
            foreach (var order in orders)
            {
                order.OrderStatus = OrderStatus.CANCELLED;
                db.Entry(order).Property<string?>("cancel_reason").CurrentValue =
                    amount == null ? "VNPAY payment expired" : "VNPAY payment unsuccessful";
            }
            foreach (var item in orders.SelectMany(o => o.OrderItems).OrderBy(i => i.VariantId))
            {
                await db.ProductVariants.Where(v => v.Id == item.VariantId)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity + item.Quantity), ct);
                if (item.FlashSaleItemId is Guid sale)
                    await db.FlashSaleItems.Where(i => i.Id == sale)
                        .ExecuteUpdateAsync(s => s.SetProperty(i => i.SoldCount, i => i.SoldCount - item.Quantity), ct);
            }
            var voucher = JsonSerializer.Deserialize<ShippingAddress>(orders[0].ShippingAddressSnapshot)?.Voucher;
            if (voucher != null)
                await db.Vouchers.Where(v => v.Code == voucher)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.UsageLimit, v => v.UsageLimit + 1), ct);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return "00";
    }

    public async Task Expire(CancellationToken ct)
    {
        // 15 minute checkout plus a grace period for delayed notifications.
        var cutoff = DateTime.SpecifyKind(DateTime.UtcNow.AddMinutes(-30), DateTimeKind.Unspecified);
        var groups = await db.Payments.Where(p => p.PaymentMethod == PaymentMethod.VNPAY &&
            p.PaymentStatus == PaymentStatus.UNPAID && p.OrderGroup.CreatedAt < cutoff)
            .OrderBy(p => p.OrderGroup.CreatedAt).Select(p => p.OrderGroupId).Take(100).ToListAsync(ct);
        foreach (var group in groups) await Settle(group, null, null, false, ct);
    }
}
