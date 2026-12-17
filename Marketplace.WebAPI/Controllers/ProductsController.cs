using System.Text.Json;
using Marketplace.Application.Catalog;
using Marketplace.Application.Shopping;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

[ApiController, Route("api/products")]
public sealed partial class ProductsController(AppDbContext db, IHttpClientFactory clients) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ProductSummary>>> Get(string? keyword, Guid? categoryId, string? sort, decimal? minPrice, decimal? maxPrice, int? rating, string? brand, CancellationToken ct)
    {
        var query = db.AvailableProducts();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(p => p.Name.ToLower().Contains(keyword.Trim().ToLower()));
        if (categoryId.HasValue) query = query.Where(p => p.CategoryId == categoryId);
        if (minPrice.HasValue) query=query.Where(p=>p.BasePrice>=minPrice);
        if (maxPrice.HasValue) query=query.Where(p=>p.BasePrice<=maxPrice);
        if (rating.HasValue) query=query.Where(p=>p.RatingAvg>=rating);
        if (!string.IsNullOrWhiteSpace(brand))
        {
            var tagged=db.ProductVariants.FromSqlInterpolated($"SELECT * FROM product_variants WHERE lower(attributes->>'Brand')={brand.Trim().ToLowerInvariant()}").Select(v=>v.ProductId);
            query=query.Where(p=>tagged.Contains(p.Id));
        }
        if (sort is not (null or "" or "price_asc" or "price_desc" or "sold"))
            return BadRequest("Use price_asc or price_desc for sorting.");
        query = sort switch
        {
            "sold" => query.OrderByDescending(p => db.OrderItems.Where(i=>i.Variant.ProductId==p.Id && i.Order.OrderStatus==OrderStatus.COMPLETED).Sum(i=>(long)i.Quantity)).ThenBy(p=>p.Id),
            "price_asc" => query.OrderBy(p => p.BasePrice).ThenBy(p => p.Id),
            "price_desc" => query.OrderByDescending(p => p.BasePrice).ThenBy(p => p.Id),
            _ => query.OrderBy(p => p.Name).ThenBy(p => p.Id)
        };
        return await query.Summaries().ToListAsync(ct);
    }

    public record Media(byte[] Content,string Mime);

    [HttpGet("media/{id:guid}")]
    public async Task<IActionResult> MediaFile(Guid id,CancellationToken ct)
    {
        var path=$"/api/products/media/{id}";
        if(!await db.AvailableProducts().AnyAsync(p=>p.ProductImages.Any(i=>i.ImageUrl==path),ct)) return NotFound();
        var media=await db.Database.SqlQuery<Media>($"""SELECT content AS "Content",mime AS "Mime" FROM product_media WHERE id={id}""").SingleOrDefaultAsync(ct);
        Response.Headers["X-Content-Type-Options"]="nosniff";
        return media==null?NotFound():File(media.Content,media.Mime);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDetail>> Detail(Guid id, bool clicked, CancellationToken ct)
    {
        var products = db.AvailableProducts();
        var p = await products.Include(x => x.Shop).Include(x => x.ProductVariants)
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (Guid.TryParse(User.Identity?.Name, out var buyer))
        {
            if (clicked)
                db.UserInteractionLogs.Add(new() { UserId = buyer, ProductId = id, ActionType = ActionType.CLICK });
            db.UserInteractionLogs.Add(new() { UserId = buyer, ProductId = id, ActionType = ActionType.VIEW });
            await db.SaveChangesAsync(ct);
        }
        var summary = await products.Where(x => x.Id == id).Summaries().SingleAsync(ct);
        var eligible=products.Where(x=>x.Id!=id && x.ProductVariants.Any(v=>v.StockQuantity>0 && v.Status==ProductVariantStatus.ACTIVE));
        var groups=db.OrderItems.Where(i=>i.Variant.ProductId==id && i.Order.OrderStatus==OrderStatus.COMPLETED).Select(i=>i.Order.OrderGroupId);
        var co=db.OrderItems.Where(i=>groups.Contains(i.Order.OrderGroupId) && i.Order.OrderStatus==OrderStatus.COMPLETED);
        var together=await eligible.Where(x=>co.Any(i=>i.Variant.ProductId==x.Id))
            .OrderByDescending(x=>co.Count(i=>i.Variant.ProductId==x.Id)).Take(6).Summaries().ToListAsync(ct);
        var related = await eligible.Where(x => x.CategoryId == p.CategoryId)
            .OrderBy(x => x.Name).ThenBy(x => x.Id).Take(6).Summaries().ToListAsync(ct);
        return new ProductDetail(summary, p.Description, p.CategoryId, new(p.ShopId, p.Shop.Name),
            p.ProductVariants.Where(v => v.Status == ProductVariantStatus.ACTIVE).OrderBy(v => v.Sku)
                .Select(v => new VariantInfo(v.Id, v.Sku, JsonSerializer.Deserialize<JsonElement>(v.Attributes),
                    v.Price, v.StockQuantity)).ToList(), related,together);
    }
}
