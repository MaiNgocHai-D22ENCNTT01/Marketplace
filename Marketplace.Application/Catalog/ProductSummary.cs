namespace Marketplace.Application.Catalog;

public sealed record ProductSummary(Guid Id, string Name, string Category, decimal Price, string? ImageUrl, decimal RatingAvg = 0, int ReviewCount = 0, Guid ShopId = default, string ShopName = "")
{
    public string? Sku { get; init; }
    public string? Brand { get; init; }
    public long? Stock { get; init; }
    public string? Description { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("thumbnail_url")]
    public string? ThumbnailUrl => ImageUrl;
}

public sealed record ProductPage(List<ProductSummary> Items, int Total, int Page, int Limit, List<string> Categories)
{
    public int TotalPages => (int)Math.Ceiling((double)Total / Limit);
}
