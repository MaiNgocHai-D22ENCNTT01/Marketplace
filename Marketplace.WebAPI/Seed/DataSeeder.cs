using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Marketplace.WebAPI.Seed;

public static partial class DataSeeder
{
    private sealed record Collection(string Slug, string Category, string Shop, string Item, string Name, decimal Price);

    private static readonly Collection[] Collections =
    [
        new("thoi-trang", "Fashion", "Fabric Studio", "tee", "Crew Neck T-Shirt", 159000),
        new("thoi-trang", "Fashion", "Fabric Studio", "polo", "Classic Polo Shirt", 229000),
        new("phu-kien", "Accessories", "City Store", "tote", "Canvas Tote Bag", 99000),
        new("phu-kien", "Accessories", "City Store", "pack", "School Backpack", 319000),
        new("dien-tu", "Electronics", "Tech Corner", "mouse", "Wireless Mouse", 219000),
        new("dien-tu", "Electronics", "Tech Corner", "audio", "Over-Ear Headphones", 459000),
        new("gia-dung", "Home & Living", "Oak House", "cup", "350 ml Ceramic Mug", 89000),
        new("gia-dung", "Home & Living", "Oak House", "bottle", "600 ml Water Bottle", 139000),
        new("van-phong-pham", "Stationery", "Paper Corner", "book", "A5 Notebook", 49000),
        new("van-phong-pham", "Stationery", "Paper Corner", "binder", "A4 Ring Binder", 69000),
        new("the-thao", "Sports", "Active Life", "weight", "2 kg Dumbbell", 179000),
        new("the-thao", "Sports", "Active Life", "mat", "6 mm Yoga Mat", 269000)
    ];

    private static readonly (string Code, string Name)[] Colors =
    [
        ("mint", "Mint"), ("navy", "Navy"), ("coral", "Coral"),
        ("sand", "Sand"), ("plum", "Plum"), ("olive", "Olive"),
        ("sky", "Sky Blue"), ("ochre", "Ochre"), ("rose", "Rose"), ("slate", "Slate")
    ];

    // Fixed identities let repeated startup preserve user edits and unrelated rows.
    private static Guid SeedId(string key) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes("Marketplace/demo/v1/" + key)).AsSpan(0, 16));

    public static async Task RunAsync(AppDbContext db, string webRoot, CancellationToken ct = default)
        => await UpdateFixturesAsync(db, true, ct);

    internal static async Task UpdateFixturesAsync(AppDbContext db, bool createDemoData, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize simultaneous API startups until commit or rollback.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(632810119)", ct);
        // Translate legacy fixtures before the seeder skips existing records.
        await ExecuteFixture("EnglishDemo.sql");
        await AddCatalogBatchAsync(db, ct);
        if (createDemoData)
        {
            await PopulateAsync(db, ct);
            await SeedReviews(db, ct);
        }
        if (!await db.ProductVariants.AnyAsync(v => v.Sku.StartsWith("DISC-"), ct))
            await InsertCatalogAsync(db, "Discovery.json.gz", ct);
        if (createDemoData || Environment.GetEnvironmentVariable("RENDER") == "true")
            await SeedFlashSale(db, ct);
        await RefreshPhotosAsync(db, ct);
        await ExecuteFixture("ReviewableOrder.sql");
        await ExecuteFixture("SellerMessages.sql");
        await transaction.CommitAsync(ct);

        async Task ExecuteFixture(string file)
        {
            using var reader = new StreamReader(typeof(DataSeeder).Assembly
                .GetManifestResourceStream("Marketplace.WebAPI.Seed." + file)
                ?? throw new InvalidOperationException($"Missing fixture {file}"));
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = await reader.ReadToEndAsync(ct);
            await command.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task RefreshPhotosAsync(AppDbContext db, CancellationToken ct)
    {
        static Stream Resource(string name) => typeof(DataSeeder).Assembly
            .GetManifestResourceStream("Marketplace.WebAPI.Seed." + name)
            ?? throw new InvalidOperationException($"Missing fixture {name}");
        using var data = new StreamReader(new System.IO.Compression.GZipStream(
            Resource("PhotoIndex.json.gz"), System.IO.Compression.CompressionMode.Decompress));
        using var sql = new StreamReader(Resource("RefreshPhotos.sql"));
        var photos = new Npgsql.NpgsqlParameter("photos", await data.ReadToEndAsync(ct));
        await db.Database.ExecuteSqlRawAsync(await sql.ReadToEndAsync(ct), new object[] { photos }, ct);
    }

    private static async Task AddCatalogBatchAsync(AppDbContext db, CancellationToken ct)
    {
        // Apply once to the original demo catalog. Do not recreate items removed by sellers.
        if (!await db.ProductVariants.AnyAsync(v => v.Sku == "REAL-DJ-1-1", ct)
            || await db.ProductVariants.AnyAsync(v => v.Sku == "REAL-DJ-22-1" || v.Sku == "REAL-DJ-23-1", ct))
            return;

        await InsertCatalogAsync(db, "AdditionalProducts.json.gz", ct);
    }

    private static async Task InsertCatalogAsync(AppDbContext db, string resource, CancellationToken ct)
    {
        static Stream Resource(string file) => typeof(DataSeeder).Assembly
            .GetManifestResourceStream("Marketplace.WebAPI.Seed." + file)
            ?? throw new InvalidOperationException($"Missing catalog resource {file}");
        using var sql = new StreamReader(Resource("ExpandCatalog.sql"));
        using var data = new StreamReader(new System.IO.Compression.GZipStream(
            Resource(resource), System.IO.Compression.CompressionMode.Decompress));
        var catalog = new Npgsql.NpgsqlParameter("catalog", await data.ReadToEndAsync(ct));
        await db.Database.ExecuteSqlRawAsync(await sql.ReadToEndAsync(ct), new object[] { catalog }, ct);
    }

    internal static async Task PopulateAsync(AppDbContext db, CancellationToken ct)
    {
        var roles = await db.Roles.ToDictionaryAsync(x => x.Name, ct);
        foreach (var name in Enum.GetValues<RoleName>())
        {
            if (roles.ContainsKey(name)) continue;
            var role = new Role { Id = SeedId("role/" + name), Name = name };
            db.Roles.Add(role);
            roles.Add(name, role);
        }

        var buyerId = SeedId("customer/demo");
        if (!await db.Users.AnyAsync(u => u.Id == buyerId || u.Email == "buyer@example.invalid", ct))
        {
            var buyer = new User { Id = buyerId, Email = "buyer@example.invalid", FullName = "Demo Customer", Cart = new Cart() };
            buyer.PasswordHash = new PasswordHasher<User>().HashPassword(buyer, "Marketplace123!");
            buyer.UserRoles.Add(new UserRole { Role = roles[RoleName.CUSTOMER] });
            db.Users.Add(buyer);
        }

        var adminId = SeedId("admin/demo");
        if (!await db.Users.AnyAsync(x => x.Id == adminId, ct))
        {
            var admin = new User { Id = adminId, Email = "admin@example.invalid", FullName = "Demo Administrator" };
            admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, "Marketplace123!");
            foreach (var name in new[] { RoleName.ADMIN, RoleName.SUPER_ADMIN })
                admin.UserRoles.Add(new UserRole { Role = roles[name] });
            db.Users.Add(admin);
        }

        var templateIds = Collections.SelectMany(line => Colors.Select(c =>
            SeedId($"product/{line.Item}/{c.Code}"))).ToArray();
        var existing = (await db.Products.Where(p => templateIds.Contains(p.Id))
            .Select(p => p.Id).ToListAsync(ct)).ToHashSet();

        foreach (var group in Collections.GroupBy(x => x.Slug))
        {
            var line = group.First();
            var category = await db.Categories.SingleOrDefaultAsync(x => x.Slug == group.Key, ct);
            if (category is null)
            {
                category = new Category { Id = SeedId("category/" + group.Key), Slug = group.Key, Name = line.Category };
                db.Categories.Add(category);
            }

            var userId = SeedId("seller/" + group.Key);
            var seller = await db.Users.FindAsync([userId], ct);
            if (seller is null)
            {
                seller = new User { Id = userId, Email = $"demo-{group.Key}@example.invalid", FullName = line.Shop };
                seller.PasswordHash = new PasswordHasher<User>().HashPassword(seller,
                    Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
                db.Users.Add(seller);
            }
            if (group.Key == "thoi-trang" && seller.Email == "demo-thoi-trang@example.invalid")
            {
                seller.Email = "seller@example.invalid";
                seller.PasswordHash = new PasswordHasher<User>().HashPassword(seller, "Marketplace123!");
            }
            var sellerRole = roles[RoleName.SELLER];
            if (!await db.UserRoles.AnyAsync(x => x.UserId == userId && x.RoleId == sellerRole.Id, ct))
                db.UserRoles.Add(new UserRole { User = seller, Role = sellerRole });

            var shop = await db.Shops.SingleOrDefaultAsync(x => x.UserId == userId, ct);
            if (shop is null)
            {
                shop = new Shop { Id = SeedId("shop/" + group.Key), Name = line.Shop, User = seller, Status = ShopStatus.ACTIVE };
                db.Shops.Add(shop);
            }

            foreach (var collection in group)
            foreach (var color in Colors)
            {
                var key = $"{collection.Item}/{color.Code}";
                var id = SeedId("product/" + key);
                if (existing.Contains(id)) continue;
                var product = new Product
                {
                    Id = id, Name = $"{collection.Name} – {color.Name}", Shop = shop,
                    Category = category, BasePrice = collection.Price,
                    Description = $"{collection.Name} in {color.Name.ToLowerInvariant()} from {line.Shop}."
                };
                product.ProductVariants.Add(new ProductVariant
                {
                    Id = SeedId("variant/" + key), Sku = $"DEMO-{collection.Item}-{color.Code}".ToUpperInvariant(),
                    Attributes = JsonSerializer.Serialize(new { color = color.Name }),
                    Price = collection.Price, StockQuantity = 25
                });
                product.ProductImages.Add(new ProductImage
                {
                    Id = SeedId("image/" + key), ImageUrl = $"/images/demo/{collection.Item}-{color.Code}.jpg",
                    IsPrimary = true
                });
                db.Products.Add(product);
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
