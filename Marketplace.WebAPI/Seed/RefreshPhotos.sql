-- Run inside the demo fixture transaction. Only replace bundled images, never seller uploads.
CREATE TEMP TABLE bundled_photos ON COMMIT DROP AS
SELECT * FROM json_to_recordset(CAST(@photos AS json))
    AS photo(product_id uuid, previous_url text, url text, embedding text);

-- Retain the image ID and variant relation. A stored generated pgvector column
-- is maintained by PostgreSQL; older writable pgvector columns need both assignments.
DO $photos$
DECLARE set_ann text := '';
BEGIN
    IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid='product_images'::regclass
               AND attname='feature_vector_ann' AND NOT attisdropped AND attgenerated='') THEN
        set_ann := ', feature_vector_ann = p.embedding::vector(1024)';
    END IF;
    EXECUTE 'UPDATE product_images i SET image_url=p.url, feature_vector=p.embedding' || set_ann ||
        ' FROM bundled_photos p WHERE
          (p.product_id IS NULL AND (i.image_url=p.previous_url OR (i.image_url=p.url AND i.feature_vector IS NULL)))
          OR (p.product_id=i.product_id AND i.is_primary AND i.image_url LIKE p.previous_url)';
END $photos$;

UPDATE reviews r SET images = ARRAY(
    SELECT COALESCE(p.url, a.original)
    FROM unnest(r.images) WITH ORDINALITY a(original, seq)
    LEFT JOIN bundled_photos p ON p.product_id IS NULL AND p.previous_url=a.original
    ORDER BY a.seq
) WHERE r.images && ARRAY(SELECT previous_url FROM bundled_photos WHERE product_id IS NULL);
