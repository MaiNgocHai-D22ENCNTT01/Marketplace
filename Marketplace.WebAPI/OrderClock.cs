using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI;

public sealed class OrderClock(IServiceScopeFactory scopes,ILogger<OrderClock> log,IConfiguration config) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(config.GetValue("OrderClock:IntervalSeconds",60),2,3600)));
        while(await timer.WaitForNextTickAsync(stop))
        {
            try
            {
                await using var scope=scopes.CreateAsyncScope();
                var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await new OnlinePayments(db).Expire(stop);
                var operations=scope.ServiceProvider.GetRequiredService<OrderOperations>();
                // Only new orders which captured a policy at checkout can expire.
                var pending=await db.Orders.FromSqlRaw("""
                    SELECT * FROM orders WHERE policy_active AND
                    ((order_status='PENDING' AND created_at + confirm_days*interval '1 day' <= now() AT TIME ZONE 'UTC')
                    OR (order_status='DELIVERED' AND delivered_at + receipt_days*interval '1 day' <= now()))
                    ORDER BY created_at LIMIT 100
                    """).Select(o=>new { o.Id,o.OrderStatus,o.OrderGroup.CustomerId }).ToListAsync(stop);
                foreach(var row in pending)
                {
                    bool expired=row.OrderStatus==OrderStatus.PENDING;
                    try
                    {
                        await operations.Transition(row.CustomerId,row.Id,expired?OrderStatus.CANCELLED:OrderStatus.COMPLETED,
                            false,stop,expired?"Seller confirmation overdue":null,expired);
                    }
                    catch(ShoppingConflict) { /* Another transition won the row lock. */ }
                }
                await using var tx=await db.Database.BeginTransactionAsync(stop);
                var late=await db.ReturnRefundRequests.FromSqlRaw("""
                    SELECT r.* FROM return_refund_requests r JOIN orders o ON o.id=r.order_id
                    WHERE o.policy_active AND r.status='PENDING' AND r.created_at <= (now() AT TIME ZONE 'UTC') - interval '3 days'
                    LIMIT 100 FOR UPDATE OF r SKIP LOCKED
                    """).Include(r=>r.Order.Shop).ToListAsync(stop);
                foreach(var r in late)
                {
                    r.Status=ReturnRefundRequestStatus.APPROVED;
                    r.AdminNote="Seller response overdue. Refund approved, settlement pending.";
                    r.RefundAmount=r.Order.TotalAmount;
                    r.Order.OrderStatus=OrderStatus.RETURNED;
                    foreach(var recipient in new[]{r.CustomerId,r.Order.Shop.UserId})
                        db.Notifications.Add(new(){UserId=recipient,Type=NotificationType.DISPUTE,Title="Return approved",Content=r.AdminNote});
                }
                await db.SaveChangesAsync(stop);
                await tx.CommitAsync(stop);
            }
            catch(OperationCanceledException) when(stop.IsCancellationRequested) { return; }
            catch(Exception ex) { log.LogError(ex,"Order deadline check failed."); }
        }
    }
}
