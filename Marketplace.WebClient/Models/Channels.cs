using Marketplace.Application.Shopping;
namespace Marketplace.WebClient.Models;

public record SellerPage(Sales Sales, List<ManagedProduct> Products, List<SellerOrder> Orders, List<Daily> Trend);
public record ProductForm(Guid? Id, ProductEdit Product, List<ShopInfo> Categories);
public sealed class AdminPage
{
    public required string[] Grants { get; init; }
    public required string Section { get; init; }
    public bool SuperAdmin { get; init; }
    public Dashboard? Stats { get; set; }
    public List<Daily> Trend { get; set; } = [];
    public List<AuditEntry> Logs { get; set; } = [];
    public List<NamedRow> Items { get; set; } = [];
    public int? PendingShops { get; set; }
    public int? OpenReports { get; set; }
    public int Total { get; set; }
    public int PageNumber { get; set; }
    public const int PageSize = 12;
    public bool Can(string permission) => Grants.Contains(permission);
}
