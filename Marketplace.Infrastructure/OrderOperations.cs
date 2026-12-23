using Marketplace.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure;

public sealed class OrderOperations(AppDbContext db)
{
    public async Task<bool> Transition(Guid actor, Guid id, OrderStatus target, bool seller, CancellationToken ct,string? reason=null,bool overdue=false)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var orders = db.Orders.Where(o => o.Id == id);
        orders = seller ? orders.Where(o => o.Shop.UserId == actor && o.Shop.Status == ShopStatus.ACTIVE)
                        : orders.Where(o => o.OrderGroup.CustomerId == actor);
        if (!await orders.AnyAsync(ct)) return false;
        if (await orders.AnyAsync(o => o.OrderGroup.Payment != null &&
            o.OrderGroup.Payment.PaymentMethod == PaymentMethod.VNPAY &&
            o.OrderGroup.Payment.PaymentStatus != PaymentStatus.PAID, ct))
            throw new ShoppingConflict("Waiting for VNPAY payment confirmation.");
        var eligible = target switch
        {
            OrderStatus.CANCELLED or OrderStatus.CONFIRMED => orders.Where(o => o.OrderStatus == OrderStatus.PENDING),
            OrderStatus.READY_FOR_PICKUP => orders.Where(o => o.OrderStatus == OrderStatus.CONFIRMED),
            OrderStatus.DELIVERED => orders.Where(o => o.OrderStatus == OrderStatus.SHIPPING),
            OrderStatus.SHIPPING => orders.Where(o => o.OrderStatus == OrderStatus.CONFIRMED || o.OrderStatus == OrderStatus.READY_FOR_PICKUP),
            OrderStatus.COMPLETED => orders.Where(o => o.OrderStatus == OrderStatus.SHIPPING || o.OrderStatus == OrderStatus.DELIVERED),
            _ => throw new ShoppingConflict("Invalid status.")
        };
        if (await eligible.ExecuteUpdateAsync(s => s.SetProperty(o => o.OrderStatus, target), ct) != 1)
            throw new ShoppingConflict("This action is unavailable in the current state.");
        if (target == OrderStatus.CANCELLED)
        {
            await orders.ExecuteUpdateAsync(x=>x.SetProperty(o=>EF.Property<string?>(o,"cancel_reason"),reason),ct);
            var cancelled=await orders.Select(o=>new {o.ShopId,o.OrderGroup.CustomerId}).SingleAsync(ct);
            if(overdue) await db.Shops.Where(s=>s.Id==cancelled.ShopId)
                .ExecuteUpdateAsync(s=>s.SetProperty(x=>EF.Property<int>(x,"penalties"),x=>EF.Property<int>(x,"penalties")+1),ct);
            db.Notifications.Add(new() { UserId=cancelled.CustomerId,Type=NotificationType.ORDER,Title="Order cancelled",Content=$"{id} · {reason}" });
            await db.SaveChangesAsync(ct);
            var items = await db.OrderItems.Where(i => i.OrderId == id).OrderBy(i => i.VariantId).ToListAsync(ct);
            foreach (var item in items)
            {
                await db.ProductVariants.Where(v => v.Id == item.VariantId)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity + item.Quantity), ct);
                if (item.FlashSaleItemId is Guid offer)
                    await db.FlashSaleItems.Where(i => i.Id == offer)
                        .ExecuteUpdateAsync(s => s.SetProperty(i => i.SoldCount, i => i.SoldCount - item.Quantity), ct);
            }
        }
        if (target is OrderStatus.COMPLETED or OrderStatus.DELIVERED)
        {
            await orders.ExecuteUpdateAsync(x => x.SetProperty(o => EF.Property<DateTime?>(o,"delivered_at"),
                o => EF.Property<DateTime?>(o,"delivered_at") ?? DateTime.UtcNow),ct);
            var info = await orders.Select(o => new { o.OrderGroupId, o.OrderGroup.CustomerId }).SingleAsync(ct);
            if (target == OrderStatus.COMPLETED)
            {
                db.Notifications.Add(new() { UserId = info.CustomerId, Title = "Review your purchase", Content = $"Order {id} is complete. Leave a review in My orders.", Type = NotificationType.ORDER });
                await db.SaveChangesAsync(ct);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM order_groups WHERE id={info.OrderGroupId} FOR UPDATE",ct);
            if (!await db.Orders.AnyAsync(o => o.OrderGroupId == info.OrderGroupId && o.OrderStatus != OrderStatus.COMPLETED &&
                o.OrderStatus != OrderStatus.DELIVERED && o.OrderStatus != OrderStatus.CANCELLED,ct))
                await db.Payments.Where(p => p.OrderGroupId == info.OrderGroupId && p.PaymentMethod == PaymentMethod.COD &&
                    p.PaymentStatus == PaymentStatus.UNPAID).ExecuteUpdateAsync(x => x.SetProperty(p => p.PaymentStatus,PaymentStatus.PAID),ct);
        }
        await tx.CommitAsync(ct);
        return true;
    }
}
