using System.Security.Cryptography;
using System.Text.Json;
using Marketplace.Application.Shopping;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Seed;

public static partial class DataSeeder
{
    private static async Task SeedReviews(AppDbContext db, CancellationToken ct)
    {
        string[] names = ["Alex Morgan", "James Miller", "Emma Davis", "Amy Taylor", "Ben Clark"];
        string[][] comments = [
            ["Soft fabric and a good fit across the shoulders.", "The color is slightly lighter than it looks online.", "The stitching around the collar is neat.", "Arrived quickly and neatly folded. It kept me cool all day at work and the color matches the photo.", "I am 165 cm tall and the size chart was accurate. The collar kept its shape after washing."],
            ["Fits A4 books.", "The straps feel sturdy and comfortable.", "I wish it had a small inside pocket.", "The straps fit over my winter coat. There is room for two books and a water bottle.", "The bottom sags a little under heavy loads, but the stitching is very even."],
            ["Paired quickly with my laptop.", "The scroll wheel feels a bit stiff.", "Comfortable grip and quiet clicks.", "It took me a minute to find the receiver inside the battery compartment. It worked as soon as I plugged it in.", "I can hear a faint click in a quiet office. It glides smoothly on my wooden desk."],
            ["Beautiful color and a smooth glaze.", "Just the right size for my morning coffee.", "The shop packed it well and it arrived intact.", "The paper padding protected the rim from chips. The glaze looks lovely in sunlight.", "I use it for my morning latte. The handle fits two fingers and the base feels steady."],
            ["Ink dries without smudging.", "The A5 size fits in my school bag.", "Nice cover. I wish the paper were a little thicker.", "I can write on both sides with a gel pen without the ink bleeding through. It fits in my school bag.", "The binding was stiff at first but loosened up after a few days. The paper is easy on the eyes."],
            ["Good grip during workouts.", "Compact and easy to store.", "Exactly the weight and color I ordered.", "Both weights arrived securely wrapped. The coating gives me a good grip even with sweaty hands.", "I use it for shoulder exercises at home. It is quiet when I set it down gently on the wooden floor."]];
        int[] stars = [5,4,5,5,5, 4,5,3,5,4, 5,3,4,5,4, 5,4,5,5,5, 5,4,3,5,4, 5,4,5,5,4];
        var lines = Collections.GroupBy(x => x.Slug).Select(g => g.First()).ToArray();
        for (var g = 0; g < lines.Length; g++)
        {
            var line = lines[g];
            var variantId = SeedId($"variant/{line.Item}/mint");
            var variant = await db.ProductVariants.Include(v => v.Product).SingleOrDefaultAsync(v => v.Id == variantId, ct);
            if (variant is null) continue;
            for (var i = 0; i < names.Length; i++)
            {
                var key = $"review/{line.Item}/{i}";
                var orderId = SeedId(key + "/order");
                if (await db.Orders.AnyAsync(o => o.Id == orderId, ct)) continue;
                var buyerId = SeedId("review/customer/" + i);
                if (await db.Users.FindAsync([buyerId], ct) is null)
                {
                    var buyer = new User { Id = buyerId, FullName = names[i], Email = $"review-{i}@example.invalid" };
                    buyer.PasswordHash = new PasswordHasher<User>().HashPassword(buyer, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
                    buyer.UserRoles.Add(new() { RoleId = await db.Roles.Where(r => r.Name == RoleName.CUSTOMER).Select(r => r.Id).SingleAsync(ct) });
                    db.Users.Add(buyer);
                }
                var date = DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(-24 + g*3+i), DateTimeKind.Unspecified);
                var order = new Order { Id = orderId, ShopId = variant.Product.ShopId, OrderStatus = OrderStatus.COMPLETED,
                    CreatedAt = date, TotalAmount = variant.Price,
                    ShippingAddressSnapshot = JsonSerializer.Serialize(new ShippingAddress(names[i], "0900000000", "123 Example Street")),
                    OrderGroup = new() { Id = SeedId(key + "/group"), CustomerId = buyerId, TotalAmount = variant.Price, CreatedAt = date } };
                var item = OrderItem.FromCart(new CartItem { Variant = variant, Quantity = 1 });
                item.Id = SeedId(key + "/item");
                item.Review = new Review { Id = SeedId(key), ProductId = variant.ProductId, CustomerId = buyerId,
                    CreatedAt = date.AddDays(2), Rating = stars[g*names.Length+i], Comment = comments[g][i],
                    Images = i == 0 ? [$"/images/demo/{line.Item}-mint.png"] : [],
                    SellerReply = i == 0 ? $"Thanks for sharing your experience with {line.Shop}!" : null };
                order.OrderItems.Add(item);
                db.Orders.Add(order);
                db.UserInteractionLogs.Add(new() { UserId = buyerId, ProductId = variant.ProductId,
                    ActionType = ActionType.REVIEW, Timestamp = date.AddDays(2) });
                await ReviewTotals.LockShop(db, order.ShopId, ct);
                await db.SaveChangesAsync(ct);
                await ReviewTotals.Refresh(db, variant.ProductId, order.ShopId, ct);
            }
        }
    }
}
