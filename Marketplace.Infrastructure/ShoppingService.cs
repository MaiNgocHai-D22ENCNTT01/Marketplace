using System.Text.Json;
using Marketplace.Application.Shopping;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure;

public sealed class ShoppingConflict(string message) : Exception(message);

public sealed class ShoppingService(AppDbContext db)
{
    // All mutations for one buyer take this lock before reading the cart.
    private async Task<Cart> LockCart(Guid buyer, CancellationToken ct)
    {
        var carts = await db.Carts.FromSqlInterpolated($"SELECT * FROM carts WHERE user_id = {buyer} FOR UPDATE")
            .ToListAsync(ct);
        return carts.SingleOrDefault() ?? throw new ShoppingConflict("No cart found for this account.");
    }

    private IQueryable<CartItem> Lines() => db.CartItems.Include(x => x.Variant).ThenInclude(v => v.Product)
        .ThenInclude(p => p.Shop).Include(x => x.Variant).ThenInclude(v => v.Product).ThenInclude(p => p.Category);

    private static bool Available(ProductVariant v) => v.Status == ProductVariantStatus.ACTIVE
        && v.Product.Status == ProductStatus.ACTIVE && v.Product.Shop.Status == ShopStatus.ACTIVE
        && v.Product.Category.Status == CategoryStatus.ACTIVE;

    public async Task<CartResult> ReadCart(Guid buyer, CancellationToken ct)
    {
        var lines = await Lines().Include(x => x.Variant.Product.ProductVariants).AsNoTrackingWithIdentityResolution().Where(x => x.Cart.UserId == buyer).OrderBy(x => x.Id).ToListAsync(ct);
        var variantIds = lines.Select(l => l.VariantId).ToArray();
        var prices = await FlashSaleQueries.LiveItems(db, DateTime.UtcNow)
            .Where(i => variantIds.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, i => i.FlashPrice, ct);
        return new(lines.GroupBy(x => new ShopInfo(x.Variant.Product.ShopId, x.Variant.Product.Shop.Name))
            .Select(g => new CartShop(g.Key, g.Select(x =>
            {
                var v = x.Variant;
                var info = new VariantInfo(v.Id, v.Sku, JsonSerializer.Deserialize<JsonElement>(v.Attributes), v.Price, v.StockQuantity);
                return new CartLine(v.Id, v.Product.Name, v.Sku, info.Label, prices.GetValueOrDefault(v.Id, v.Price), x.Quantity,
                    v.Product.ProductVariants.Where(a => AvailableVariant(a)).Select(a => new ShopInfo(a.Id,a.Sku)).ToList(),Available(v)?v.StockQuantity:0);
            }).ToList())).ToList());
    }

    private static bool AvailableVariant(ProductVariant v) => v.Status == ProductVariantStatus.ACTIVE && v.StockQuantity > 0;

    public async Task Update(Guid buyer, Guid oldId, AddItemRequest input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var cart = await LockCart(buyer,ct);
        var line = await Lines().SingleOrDefaultAsync(x => x.CartId == cart.Id && x.VariantId == oldId,ct);
        var variant = await db.ProductVariants.Include(v => v.Product.Shop).Include(v => v.Product.Category)
            .SingleOrDefaultAsync(v => v.Id == input.VariantId,ct);
        if (line == null || variant == null || variant.ProductId != line.Variant.ProductId ||
            !Available(variant) || input.Quantity > variant.StockQuantity)
            throw new ShoppingConflict("Choose an available option and quantity.");
        if (oldId != input.VariantId && await db.CartItems.AnyAsync(x => x.CartId == cart.Id && x.VariantId == input.VariantId,ct))
            throw new ShoppingConflict("That variant is already in your cart.");
        line.Variant = variant;
        line.Quantity = input.Quantity;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task Add(Guid buyer, AddItemRequest input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var cart = await LockCart(buyer, ct);
        var v = await db.ProductVariants.Include(v => v.Product.Shop).Include(v => v.Product.Category)
            .SingleOrDefaultAsync(v => v.Id == input.VariantId, ct);
        if (v is null || !Available(v)) throw new ShoppingConflict("This variant is unavailable.");
        var line = await db.CartItems.SingleOrDefaultAsync(x => x.CartId == cart.Id && x.VariantId == input.VariantId, ct);
        var quantity = (long)(line?.Quantity ?? 0) + input.Quantity;
        if (quantity > v.StockQuantity) throw new ShoppingConflict("The quantity in your cart exceeds available stock.");
        if (line is null) db.CartItems.Add(new CartItem { CartId = cart.Id, VariantId = v.Id, Quantity = input.Quantity });
        else line.Quantity = (int)quantity;
        db.UserInteractionLogs.Add(new() { UserId = buyer, ProductId = v.ProductId, ActionType = ActionType.ADD_TO_CART });
        cart.UpdatedAt = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task Remove(Guid buyer, Guid variantId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var cart = await LockCart(buyer, ct);
        await db.CartItems.Where(x => x.CartId == cart.Id && x.VariantId == variantId).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<CheckoutResult> Checkout(Guid buyer, ShippingAddress address, CancellationToken ct, bool preview = false,
        Func<Guid, decimal, string>? pay = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var cart = await LockCart(buyer, ct);
        // Lock shared stock rows in a stable order across all shoppers, then read current prices and quantities.
        await db.Database.ExecuteSqlInterpolatedAsync($@"SELECT id FROM product_variants
            WHERE id IN (SELECT variant_id FROM cart_items WHERE cart_id = {cart.Id})
            ORDER BY id FOR UPDATE", ct);
        var lines = await Lines().Where(x => x.CartId == cart.Id).OrderBy(x => x.VariantId).ToListAsync(ct);
        if (address.Selected != null)
        {
            lines.RemoveAll(l => !address.Selected.Contains(l.VariantId));
            if (lines.Count != address.Selected.Length) throw new ShoppingConflict("Refresh your cart and select items again.");
        }
        if (address.AddressId is Guid aid && !await db.Addresses.AnyAsync(a => a.Id == aid && a.UserId == buyer,ct))
            throw new ShoppingConflict("Invalid address.");
        if (address.Delivery is not ("STANDARD" or "EXPRESS" or "ECONOMY") || address.Method is not ("COD" or "VNPAY"))
            throw new ShoppingConflict("Invalid delivery or payment method.");
        Voucher? voucher = null;
        if (!string.IsNullOrWhiteSpace(address.Voucher))
        {
            var code = address.Voucher.Trim().ToUpperInvariant();
            voucher = (await db.Vouchers.FromSqlInterpolated($"SELECT * FROM vouchers WHERE code={code} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
            var now = DateTime.UtcNow;
            if (voucher == null || voucher.Status != VoucherStatus.ACTIVE || voucher.StartDate > now || voucher.EndDate <= now ||
                voucher.UsageLimit < 1 || !lines.Any(x => x.Variant.Product.ShopId == voucher.ShopId))
                throw new ShoppingConflict("Voucher unavailable for this order.");
            voucher.UsageLimit--;
        }
        if (lines.Count == 0) throw new ShoppingConflict("Your cart is empty.");
        var ids = lines.Select(l => l.VariantId).ToArray();
        // All checkouts and approvals take the variant lock before reading a sale allocation.
        var offers = await FlashSaleQueries.LiveItems(db, DateTime.UtcNow).Where(i => ids.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, ct);
        var offerIds = offers.Values.Select(i => i.Id).ToArray();
        var purchases = await db.OrderItems.Where(i => i.FlashSaleItemId.HasValue && offerIds.Contains(i.FlashSaleItemId.Value)
            && i.Order.OrderGroup.CustomerId == buyer && i.Order.OrderStatus != OrderStatus.CANCELLED)
            .GroupBy(i => i.FlashSaleItemId!.Value).Select(g => new { Id = g.Key, Quantity = g.Sum(i => (long)i.Quantity) })
            .ToDictionaryAsync(x => x.Id, x => x.Quantity, ct);
        var group = new OrderGroup { Id = Guid.NewGuid(), CustomerId = buyer };
        if (address.Method == "VNPAY")
            group.CreatedAt = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        var settings = await db.Database.SqlQueryRaw<Rules>("SELECT fee AS \"Fee\",return_days AS \"ReturnDays\",confirm_days AS \"ConfirmDays\",receipt_days AS \"ReceiptDays\" FROM market_settings").SingleAsync(ct);
        var shipping = JsonSerializer.Serialize(address with { Selected = null, Voucher = address.Method == "VNPAY" ? voucher?.Code : null });
        foreach (var shop in lines.GroupBy(x => x.Variant.Product.ShopId))
        {
            var order = new Order { ShopId = shop.Key, ShippingAddressSnapshot = shipping };
            foreach (var line in shop)
            {
                var v = line.Variant;
                var item = OrderItem.FromCart(line);
                if (offers.TryGetValue(v.Id, out var offer))
                {
                    if (line.Quantity > offer.TotalQuota - offer.SoldCount)
                        throw new ShoppingConflict($"Not enough flash sale units for {v.Product.Name}. Only {offer.TotalQuota-offer.SoldCount} left.");
                    if (line.Quantity + purchases.GetValueOrDefault(offer.Id) > offer.MaxPerUser)
                        throw new ShoppingConflict($"Flash sale limit of {offer.MaxPerUser} units per customer for {v.Product.Name}.");
                    offer.SoldCount += line.Quantity;
                    item.FlashSaleItemId = offer.Id;
                    item.UnitPriceSnapshot = offer.FlashPrice;
                }
                if (!Available(v) || v.StockQuantity < line.Quantity)
                    throw new ShoppingConflict($"Out of stock or unavailable — {v.Product.Name} ({v.Sku}).");
                v.StockQuantity -= line.Quantity;
                order.OrderItems.Add(item);
                order.TotalAmount += item.UnitPriceSnapshot * line.Quantity;
            }
            order.ShippingFee = address.Delivery switch { "EXPRESS" => 35000m, "ECONOMY" => 10000m, _ => 0m };
            if (voucher != null && voucher.ShopId == shop.Key)
            {
                if (order.TotalAmount < voucher.MinOrderValue) throw new ShoppingConflict("Voucher minimum not reached.");
                order.DiscountAmount = Math.Min(decimal.Floor(order.TotalAmount * .9m),
                    voucher.DiscountType == DiscountType.PERCENTAGE ? decimal.Floor(order.TotalAmount * voucher.DiscountValue / 100) : voucher.DiscountValue);
            }
            order.TotalAmount += order.ShippingFee - order.DiscountAmount;
            if (address.Method == "COD")
                db.Notifications.Add(new() { UserId = shop.First().Variant.Product.Shop.UserId, Title = "New order", Content = "Check your seller dashboard.", Type = NotificationType.ORDER });
            group.Orders.Add(order);
            db.Entry(order).Property<bool>("policy_active").CurrentValue = true;
            db.Entry(order).Property<int>("receipt_days").CurrentValue = settings.ReceiptDays;
            db.Entry(order).Property<decimal>("fee_rate").CurrentValue = settings.Fee;
            db.Entry(order).Property<int>("return_days").CurrentValue = settings.ReturnDays;
            db.Entry(order).Property<int>("confirm_days").CurrentValue = settings.ConfirmDays;
            group.TotalAmount += order.TotalAmount;
        }
        if (group.TotalAmount > 9999999999.99m) throw new ShoppingConflict("The order total exceeds the allowed limit.");
        string? paymentUrl = null;
        if (address.Method == "VNPAY")
            paymentUrl = pay?.Invoke(group.Id, group.TotalAmount)
                ?? throw new ShoppingConflict("VNPAY is unavailable. Choose cash on delivery.");
        if (preview) return new(Guid.Empty,group.TotalAmount,group.Orders.Count);
        if (address.Method == "COD")
            foreach (var id in lines.Select(x => x.Variant.ProductId).Distinct())
                db.UserInteractionLogs.Add(new() { UserId = buyer, ProductId = id, ActionType = ActionType.PURCHASE });
        group.Payment = new Payment { PaymentMethod = Enum.Parse<PaymentMethod>(address.Method), Amount = group.TotalAmount };
        db.OrderGroups.Add(group);
        db.CartItems.RemoveRange(lines);
        cart.UpdatedAt = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(group.Id, group.TotalAmount, group.Orders.Count, paymentUrl);
    }

    public async Task<List<PurchasedOrder>> History(Guid buyer, CancellationToken ct)
    {
        var orders = await db.Orders.Where(o => o.OrderGroup.CustomerId == buyer)
            .AsSplitQuery().Include(o=>o.ReturnRefundRequests).Include(o => o.OrderGroup.Payment).Include(o => o.Shop).Include(o => o.OrderItems).ThenInclude(i => i.Review).OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.Id).ToListAsync(ct);
        // Fetch current thumbnails in one query. Keep names and prices from checkout.
        var ids = orders.SelectMany(o => o.OrderItems).Select(i => i.VariantId).Distinct().ToArray();
        var media = await db.ProductVariants.Where(v => ids.Contains(v.Id) &&
                v.Product.Status == ProductStatus.ACTIVE && v.Product.Shop.Status == ShopStatus.ACTIVE)
            .Select(v => new { v.Id, v.ProductId, Image = v.Product.ProductImages
                .Where(p => p.VariantId == v.Id || p.VariantId == null)
                .OrderByDescending(p => p.VariantId == v.Id).ThenByDescending(p => p.IsPrimary)
                .ThenBy(p => p.Id).Select(p => p.ImageUrl).FirstOrDefault() })
            .ToDictionaryAsync(v => v.Id,ct);
        return orders.Select(o => new PurchasedOrder(o.Id, o.OrderGroupId, new(o.ShopId, o.Shop.Name), o.CreatedAt,
            o.OrderStatus.ToString(), o.TotalAmount, JsonSerializer.Deserialize<ShippingAddress>(o.ShippingAddressSnapshot)!,
            o.OrderItems.OrderBy(i => i.Id).Select(i => new PurchasedItem(i.ProductNameSnapshot,
                JsonSerializer.Deserialize<JsonElement>(i.VariantSnapshot), i.UnitPriceSnapshot, i.Quantity, i.Id, i.Review != null,
                    i.Review != null && i.Review.Status==ReviewStatus.ACTIVE && i.Review.CreatedAt>=DateTime.UtcNow.AddDays(-30)
                    && !db.Entry(i.Review).Property<bool>("edited").CurrentValue,i.Review?.Rating??0,i.Review?.Comment,
                    media.GetValueOrDefault(i.VariantId)?.ProductId,media.GetValueOrDefault(i.VariantId)?.Image)).ToList(), o.OrderGroup.Payment?.PaymentStatus.ToString() ?? "UNPAID", o.ShippingFee, o.DiscountAmount, db.Entry(o).Property<string?>("tracking").CurrentValue,
                    o.OrderStatus==OrderStatus.DELIVERED && o.ReturnRefundRequests.Count==0 &&
                    db.Entry(o).Property<DateTime?>("delivered_at").CurrentValue?.AddDays(db.Entry(o).Property<int>("return_days").CurrentValue)>=DateTime.UtcNow)).ToList();
    }
}
