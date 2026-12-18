using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Marketplace.Application.Catalog;
using Marketplace.Application.Shopping;

namespace Marketplace.WebClient;

// Old API versions can still return the original catalog during independent deployments.
// Only map known display fields. Never rewrite tokens, URLs, messages or submitted forms.
internal static class EnglishCatalog
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Điện thoại & Máy tính bảng"] = "Phones & Tablets",
        ["Thời trang Nam"] = "Men's Clothing",
        ["Giày dép & Phụ kiện"] = "Footwear & Accessories",
        ["Thời trang Nữ"] = "Women's Clothing",
        ["Mỹ phẩm"] = "Beauty",
        ["Nước hoa"] = "Fragrances",
        ["Nội thất"] = "Furniture",
        ["Đồ gia dụng"] = "Home Essentials",
        ["Phụ kiện điện thoại"] = "Phone Accessories",
        ["Đồng hồ"] = "Watches",
        ["Túi xách"] = "Handbags",
        ["Trang sức"] = "Jewelry",
        ["Kính mắt"] = "Eyewear",
        ["Thể thao & Dã ngoại"] = "Sports & Outdoors",
        ["Thực phẩm"] = "Groceries",
        ["Xe máy"] = "Motorcycles",
        ["Ô tô"] = "Cars",
        ["Thời trang"] = "Fashion",
        ["Studio Vải"] = "Fabric Studio",
        ["Phụ kiện"] = "Accessories",
        ["Tiệm Phố"] = "City Store",
        ["Điện tử"] = "Electronics",
        ["Góc Công Nghệ"] = "Tech Corner",
        ["Gia dụng"] = "Home & Living",
        ["Nhà Mộc"] = "Oak House",
        ["Văn phòng phẩm"] = "Stationery",
        ["Góc Giấy"] = "Paper Corner",
        ["Thể thao"] = "Sports",
        ["Nhịp Sống"] = "Active Life",
        ["Áo polo cổ bẻ – Be cát"] = "Classic Polo Shirt – Sand",
        ["Áo polo cổ bẻ - Be cát"] = "Classic Polo Shirt – Sand",
        ["Be cát"] = "Sand",
        ["Đen"] = "Black",
        ["Theo ảnh"] = "As pictured",
        ["Bạc"] = "Silver",
        ["Tiêu chuẩn"] = "Standard",
        ["Khách hàng mẫu"] = "Demo Customer",
        ["Quản trị viên mẫu"] = "Demo Administrator",
        ["Flash Sale trong 3 giờ"] = "Three-hour flash sale",
        ["Khách mô phỏng 1"] = "Demo customer 1",
        ["Khách mô phỏng 2"] = "Demo customer 2",
        ["Khách mô phỏng 3"] = "Demo customer 3",
        ["[Đánh giá mô phỏng] Sản phẩm đẹp, đóng gói cẩn thận."] = "[Demo review] Looks great and arrived well packaged.",
        ["[Đánh giá mô phỏng] Hình ảnh rõ ràng, chất lượng phù hợp giá tiền."] = "[Demo review] The photos are accurate. Good value for money.",
        ["[Đánh giá mô phỏng] Mẫu mã ưng ý, dễ sử dụng."] = "[Demo review] I like the design and find it easy to use.",
    };

    public static string Display(string value)
    {
        if (value.Length == 0 || value.All(char.IsAscii)) return value;
        if (Labels.TryGetValue(value.Trim().Normalize(), out var label)) return label;
        const string footer = "[DỮ LIỆU MÔ PHỎNG] Nguồn: DummyJSON. Giá quy đổi tham khảo; màu/cỡ, tồn kho và đánh giá là dữ liệu demo.";
        if (value.EndsWith(footer, StringComparison.Ordinal))
        {
            var split = value.IndexOf(" — ", StringComparison.Ordinal);
            if (split > 0 && Labels.TryGetValue(value[..split], out var category))
                return category + value[split..^footer.Length] +
                    "[DEMO DATA] Source — DummyJSON. Prices are estimates. Options, stock and reviews are simulated.";
        }
        return value;
    }

    public static string Variant(string value) =>
        string.Join(" · ", value.Split(" · ").Select(Display));

    private sealed class LabelConverter(bool variant) : JsonConverter<string>
    {
        public override string Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var value = reader.GetString()!;
            return variant ? Variant(value) : Display(value);
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
            => writer.WriteStringValue(value);
    }

    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(info =>
        {
            if (info.Type != typeof(ProductSummary) && info.Type != typeof(PublicShop) &&
                info.Type != typeof(ShopCategory) && info.Type != typeof(ShopInfo) &&
                info.Type != typeof(VisualResult) && info.Type != typeof(ProductDetail) &&
                info.Type != typeof(SaleCampaign) && info.Type != typeof(SaleItem) &&
                info.Type != typeof(ReviewRow) && info.Type != typeof(CartLine) &&
                info.Type != typeof(NamedRow)) return;

            foreach (var field in info.Properties)
                if (field.PropertyType == typeof(string) && field.Name is
                    "category" or "shopName" or "name" or "description" or "buyer" or "comment"
                    or "title" or "campaignTitle" or "variant")
                    field.CustomConverter = new LabelConverter(field.Name == "variant");
        })
    };
}
