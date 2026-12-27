-- Legacy batches only supply a slug. Reuse categories already translated to English.
INSERT INTO categories(id, name, slug, status)
SELECT DISTINCT b.category_id, b.category, b.slug, 'ACTIVE'
FROM json_to_recordset(CAST(@catalog AS json)) AS b(
    category_id uuid, category text, slug text, shop_id uuid)
JOIN shops s ON s.id=b.shop_id AND s.status='ACTIVE'
WHERE b.category_id IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM categories c WHERE c.name=b.category OR c.slug=b.slug)
ON CONFLICT DO NOTHING;

-- Each variant and photo must belong to a product inserted by this statement.
WITH batch AS (
    SELECT * FROM json_to_recordset(CAST(@catalog AS json)) AS b(
        id uuid, shop_id uuid, slug text, category text, title text, description text,
        price numeric, variants json, photos json)
), added AS (
    INSERT INTO products(id, shop_id, category_id, name, description, base_price, status)
    SELECT b.id, b.shop_id, c.id, b.title, b.description, b.price, 'ACTIVE'
    FROM batch b
    JOIN shops s ON s.id=b.shop_id AND s.status='ACTIVE'
    JOIN categories c ON c.status='ACTIVE' AND
        ((b.category IS NULL AND c.slug=b.slug) OR c.name=b.category)
    WHERE NOT EXISTS (SELECT 1 FROM products p WHERE p.shop_id=b.shop_id AND lower(p.name)=lower(b.title))
      AND NOT EXISTS (SELECT 1 FROM json_to_recordset(b.variants) v(sku text)
                      JOIN product_variants pv ON pv.sku=v.sku)
    ON CONFLICT (id) DO NOTHING RETURNING id
), options AS (
    INSERT INTO product_variants(id, product_id, sku, attributes, price, stock_quantity, status)
    SELECT v.id, b.id, v.sku, v.attributes, b.price, v.stock, 'ACTIVE'
    FROM batch b JOIN added USING (id)
    CROSS JOIN LATERAL json_to_recordset(b.variants) v(id uuid, sku text, attributes json, stock int)
)
INSERT INTO product_images(id, product_id, image_url, is_primary, feature_vector)
SELECT i.id, b.id, i.url, i.main, i.vector
FROM batch b JOIN added USING (id)
CROSS JOIN LATERAL json_to_recordset(b.photos) i(id uuid, url text, main boolean, vector text);
