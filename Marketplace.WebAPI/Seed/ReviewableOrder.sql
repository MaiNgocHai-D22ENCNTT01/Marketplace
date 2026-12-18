-- One historical purchase for the original demo buyer and shop only.
-- Only newly inserted groups produce children, so submitting a review is permanent.
WITH demo AS (
    SELECT u.id AS buyer, p.shop_id, p.name, v.id AS variant, v.price, v.sku, v.attributes
    FROM users u
    -- Some deployments removed unused DEMO-* variants after the catalog import.
    JOIN (VALUES
        (1, 'DEMO-MOUSE-MINT', 'a6b18170-b25e-94fd-4049-893b3904d000'::uuid),
        (2, 'REAL-DJ-184-1',   '8c7bd21e-d699-0bcd-2ba5-9584143de481'::uuid),
        (3, 'REAL-DJ-22-1',    '403238ed-3663-b9e4-68b6-129212c3a15a'::uuid)
    ) AS sample(priority, sku, shop_id) ON true
    JOIN product_variants v ON v.sku = sample.sku AND v.status = 'ACTIVE'
    JOIN products p ON p.id = v.product_id AND p.status = 'ACTIVE'
    JOIN shops s ON s.id = p.shop_id AND s.status = 'ACTIVE'
    WHERE u.id = 'a44c6b06-d927-9ade-578d-b8a482cae08a'
      AND u.email = 'buyer@example.invalid' AND u.status = 'ACTIVE'
      AND s.id = sample.shop_id
    ORDER BY sample.priority, v.id
    LIMIT 1
), purchase AS (
    INSERT INTO order_groups(id, customer_id, total_amount, created_at)
    SELECT 'd66834e1-613e-4165-a7b1-2994e011bad9', buyer, price, now() - interval '2 days'
    FROM demo ON CONFLICT (id) DO NOTHING
    RETURNING id, created_at, total_amount
), delivered AS (
    INSERT INTO orders(id, order_group_id, shop_id, order_status, total_amount,
                       shipping_address_snapshot, shipping_fee, discount_amount, created_at, delivered_at)
    SELECT 'da6b21e8-08e2-469e-b120-47bf297dd708', g.id, d.shop_id, 'COMPLETED', d.price,
           json_build_object('RecipientName','Demo Customer','Phone','0900000000',
                             'DetailAddress','123 Example Street (demo only)','Delivery','STANDARD','Method','COD'),
           0, 0, g.created_at, now() - interval '1 hour'
    FROM purchase g CROSS JOIN demo d
    RETURNING id, order_group_id, total_amount, delivered_at
), paid AS (
    INSERT INTO payments(order_group_id, payment_method, payment_status, amount, paid_at)
    SELECT order_group_id, 'COD', 'PAID', total_amount, delivered_at FROM delivered
)
INSERT INTO order_items(order_id, variant_id, product_name_snapshot, variant_snapshot, unit_price_snapshot, quantity)
SELECT o.id, d.variant, d.name, json_build_object('sku',d.sku,'attributes',d.attributes), d.price, 1
FROM delivered o CROSS JOIN demo d;
