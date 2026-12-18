using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using Marketplace.Application.Catalog;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

public sealed class CatalogFilter : IValidatableObject
{
    [StringLength(256)] public string? Keyword { get; init; }
    [StringLength(255)] public string? Category { get; init; }
    public Guid? CategoryId { get; init; }
    [StringLength(128)] public string? Brand { get; init; }
    [Range(1, 5)] public int? Rating { get; init; }
    [Range(typeof(decimal), "0", "9999999999999999")] public decimal? MinPrice { get; init; }
    [Range(typeof(decimal), "0", "9999999999999999")] public decimal? MaxPrice { get; init; }
    [Range(1, 1000000)] public int? Page { get; init; }
    [Range(1, 100)] public int? Limit { get; init; }
    public string? SortBy { get; init; }
    public string? Sort { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (MinPrice > MaxPrice) yield return new("Minimum price exceeds maximum price.");
        if ((SortBy ?? Sort) is not (null or "price_asc" or "price_desc" or "newest" or "sold" or "name"))
            yield return new("Unsupported sort order.");
        if (new[] { Keyword, Category, Brand }.Any(s => s?.Any(char.IsControl) == true))
            yield return new("Invalid search text.");
    }
}

public sealed partial class ProductsController
{
    private const string Accents = "aàáảãạăằắẳẵặâầấẩẫậeèéẻẽẹêềếểễệiìíỉĩịoòóỏõọôồốổỗộơờớởỡợuùúủũụưừứửữựyỳýỷỹỵđ";
    private static readonly string Source = Accents + Accents.ToUpperInvariant() + "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private static readonly string Target = string.Concat(Source.Select(c => char.ToLowerInvariant(c) == 'đ'
        ? 'd' : char.ToLowerInvariant(c.ToString().Normalize(NormalizationForm.FormD)[0])));

    private static string AppSearchKey(string text) => string.Concat(text.Trim().Normalize().Select(c =>
    {
        var position = Source.IndexOf(c);
        return position >= 0 ? Target[position] : char.ToLowerInvariant(c);
    }));

    // Preserve bilingual discovery after demo names have been translated to English.
    private sealed record Labels(Dictionary<string,string> Products, Dictionary<string,string> Categories,
        Dictionary<Guid,string> Brands);
    private static readonly Labels Demo = ReadLabels();

    private static Labels ReadLabels()
    {
        using var file = typeof(ProductsController).Assembly.GetManifestResourceStream("Marketplace.WebAPI.Seed.SearchLabels.json")!;
        return JsonSerializer.Deserialize<Labels>(file)!;
    }

    private static string[] Aliases(Dictionary<string,string> labels, string key, bool exact = false)
    {
        bool Match(string value) => exact ? AppSearchKey(value) == key : AppSearchKey(value).Contains(key);
        return labels.Where(x => Match(x.Key) || Match(x.Value)).SelectMany(x => new[] { x.Key, x.Value }).ToArray();
    }

    private IQueryable<Product> Filter(CatalogFilter f)
    {
        var products = db.AvailableProducts();
        if (f.CategoryId is Guid id) products = products.Where(p => p.CategoryId == id);
        if (Guid.TryParse(f.Category, out var categoryId))
            products = products.Where(p => p.CategoryId == categoryId);
        else if (!string.IsNullOrWhiteSpace(f.Category))
        {
            var category = AppSearchKey(f.Category);
            var aliases = Aliases(Demo.Categories, category, true);
            products = products.Where(p => aliases.Contains(p.Category.Name) || p.Category.Slug == category ||
                AppDbContext.Translate(p.Category.Name.ToLower(), Source, Target) == category);
        }
        if (f.MinPrice.HasValue) products = products.Where(p => p.BasePrice >= f.MinPrice);
        if (f.MaxPrice.HasValue) products = products.Where(p => p.BasePrice <= f.MaxPrice);
        if (f.Rating.HasValue) products = products.Where(p => p.RatingAvg >= f.Rating);

        var variants = db.ProductVariants.Where(v => v.Status == ProductVariantStatus.ACTIVE)
            .Select(v => new { v.ProductId, v.Sku, Brand = AppDbContext.JsonText(v.Attributes, "Brand")
                ?? AppDbContext.JsonText(v.Attributes, "brand") ?? "" });
        if (!string.IsNullOrWhiteSpace(f.Brand))
        {
            var brand = AppSearchKey(f.Brand);
            var ids = Demo.Brands.Where(x => AppSearchKey(x.Value) == brand).Select(x => x.Key).ToArray();
            products = products.Where(p => variants.Any(v => v.ProductId == p.Id &&
                (AppDbContext.Translate(v.Brand.ToLower(), Source, Target) == brand ||
                 (v.Brand == "" && ids.Contains(p.Id)))));
        }
        if (string.IsNullOrWhiteSpace(f.Keyword)) return products;

        var key = AppSearchKey(f.Keyword);
        var names = Aliases(Demo.Products, key);
        var categories = Aliases(Demo.Categories, key);
        var brands = Demo.Brands.Where(x => AppSearchKey(x.Value).Contains(key)).Select(x => x.Key).ToArray();
        return products.Where(p =>
            AppDbContext.Translate(p.Name.ToLower(), Source, Target).Contains(key) ||
            names.Contains(AppDbContext.SplitPart(p.Name, " – ", 1)) ||
            AppDbContext.Translate(p.Category.Name.ToLower(), Source, Target).Contains(key) ||
            categories.Contains(p.Category.Name) ||
            variants.Any(v => v.ProductId == p.Id &&
                (AppDbContext.Translate(v.Sku.ToLower(), Source, Target).Contains(key) ||
                 AppDbContext.Translate(v.Brand.ToLower(), Source, Target).Contains(key) ||
                 (v.Brand == "" && brands.Contains(p.Id)))));
    }

    private IQueryable<Product> Sorted(CatalogFilter f)
    {
        var query = Filter(f);
        return (f.SortBy ?? f.Sort) switch
        {
            "newest" => query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id),
            "sold" => query.OrderByDescending(p => db.OrderItems.Where(i => i.Variant.ProductId == p.Id &&
                i.Order.OrderStatus == OrderStatus.COMPLETED).Sum(i => (long)i.Quantity)).ThenBy(p => p.Id),
            "price_asc" => query.OrderBy(p => p.BasePrice).ThenBy(p => p.Id),
            "price_desc" => query.OrderByDescending(p => p.BasePrice).ThenBy(p => p.Id),
            _ => query.OrderBy(p => p.Name).ThenBy(p => p.Id)
        };
    }

    // Existing clients consume a bare array. New clients can also opt in via paging parameters.
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] CatalogFilter filter, CancellationToken ct)
    {
        if (filter.Page != null || filter.Limit != null || filter.SortBy != null || filter.Category != null)
            return Ok(await Search(filter, ct));
        return Ok(await Sorted(filter).Summaries().ToListAsync(ct));
    }

    [HttpGet("search")]
    public async Task<ProductPage> Search([FromQuery] CatalogFilter filter, CancellationToken ct)
    {
        var page = filter.Page ?? 1;
        var limit = filter.Limit ?? 24;
        var query = Sorted(filter);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * limit).Take(limit).Summaries().ToListAsync(ct);
        var ids = items.Select(x => x.Id).ToArray();
        var details = await db.Products.Where(p => ids.Contains(p.Id)).Select(p => new {
            p.Id, p.Description,
            Variants = p.ProductVariants.Where(v => v.Status == ProductVariantStatus.ACTIVE)
                .OrderBy(v => v.Price).ThenBy(v => v.Id)
                .Select(v => new { v.Sku, v.StockQuantity, Brand = AppDbContext.JsonText(v.Attributes, "Brand")
                    ?? AppDbContext.JsonText(v.Attributes, "brand") }).ToList()
        }).ToDictionaryAsync(x => x.Id, ct);
        var key = AppSearchKey(filter.Keyword ?? "");
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (!details.TryGetValue(item.Id, out var detail)) continue;
            var variants = detail.Variants;
            var match = variants.FirstOrDefault(v => AppSearchKey(v.Sku).Contains(key)) ?? variants.FirstOrDefault();
            items[i] = item with { Description = detail.Description, Sku = match?.Sku,
                Brand = match?.Brand ?? variants.FirstOrDefault(v => v.Brand != null)?.Brand ?? Demo.Brands.GetValueOrDefault(item.Id),
                Stock = variants.Sum(v => (long)v.StockQuantity) };
        }
        var categories = await db.AvailableProducts().Select(p => p.Category.Name).Distinct().OrderBy(n => n).ToListAsync(ct);
        return new(items, total, page, limit, categories);
    }
}
