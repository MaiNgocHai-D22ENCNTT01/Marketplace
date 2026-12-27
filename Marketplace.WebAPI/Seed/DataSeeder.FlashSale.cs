using Marketplace.Domain.Enums;
using Marketplace.Domain.Entities;
using Marketplace.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Seed;

public static partial class DataSeeder
{
    private static async Task SeedFlashSale(AppDbContext db, CancellationToken ct)
    {
        // One campaign per demo database. The caller holds the fixture transaction lock.
        var id = SeedId("campaign/graduation-showcase-2026");
        if (await db.FlashSaleCampaigns.AnyAsync(c => c.Id == id, ct)) return;

        var start = DateTime.UtcNow;
        var end = start.AddHours(72);
        var shops = Collections.Select(c => SeedId("shop/" + c.Slug)).Distinct().ToArray();
        var featured = new[] { 101, 106, 107, 6, 79, 95, 147, 152, 133, 110, 8, 99,
            105, 108, 109, 128, 130, 144, 151, 153, 27, 32, 103, 100 };
        var skus = featured.Select(n => $"REAL-DJ-{n}-1")
            .Concat(Collections.Select(c => $"DEMO-{c.Item.ToUpperInvariant()}-MINT")).ToArray();
        var eligible = await db.ProductVariants
            .Where(v => shops.Contains(v.Product.ShopId) && skus.Contains(v.Sku)
                && v.Status == ProductVariantStatus.ACTIVE && v.StockQuantity > 0 && v.Price >= 100
                && v.Product.Status == ProductStatus.ACTIVE && v.Product.Category.Status == CategoryStatus.ACTIVE
                && v.Product.Shop.Status == ShopStatus.ACTIVE && v.Product.Shop.User.Status == UserStatus.ACTIVE
                && v.Product.ProductImages.Any()
                && !db.FlashSaleItems.Any(i => i.VariantId == v.Id && i.Status == SaleItemStatus.APPROVED
                    && i.Campaign.StartTime <= end && i.Campaign.EndTime >= start))
            .Select(v => new { v.Id, v.ProductId, v.Product.ShopId, v.Price, v.StockQuantity, v.Sku })
            .ToListAsync(ct);
        var variants = eligible.OrderBy(v => Array.IndexOf(skus, v.Sku))
            .DistinctBy(v => v.ProductId).Take(12).ToArray();
        if (variants.Length < 10) return;

        var campaign = new FlashSaleCampaign { Id = id, Title = "The 72-hour edit", StartTime = start,
            EndTime = end, Status = CampaignStatus.ACTIVE };
        int[] discounts = [25, 40, 30, 50, 35, 20, 45, 30, 25, 40, 35, 50];
        for (var index = 0; index < variants.Length; index++)
        {
            var v = variants[index];
            var quota = Math.Min(10, v.StockQuantity);
            db.FlashSaleItems.Add(new FlashSaleItem { Campaign = campaign, VariantId = v.Id, ShopId = v.ShopId,
                FlashPrice = decimal.Round(v.Price * (100 - discounts[index]) / 100m, 2),
                TotalQuota = quota, MaxPerUser = Math.Min(2, quota), Status = SaleItemStatus.APPROVED });
        }
        await db.SaveChangesAsync(ct);
    }
}
