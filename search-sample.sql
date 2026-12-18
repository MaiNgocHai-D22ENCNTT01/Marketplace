-- Session-only example of the product fields returned by GET /api/products/search.
-- Database tables are already defined by the project's EF Core migrations.
BEGIN;
CREATE TEMP TABLE search_sample (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name varchar(255) NOT NULL,
    sku text NOT NULL UNIQUE,
    category text NOT NULL,
    brand text,
    price numeric(18,2) NOT NULL CHECK (price >= 0),
    stock integer NOT NULL CHECK (stock >= 0),
    description text,
    thumbnail_url text
) ON COMMIT DROP;

INSERT INTO search_sample (name, sku, category, brand, price, stock, description, thumbnail_url) VALUES
('Áo thun cổ tròn', 'DEMO-TEE-MINT', 'Thời trang', 'Fabric Studio', 159000, 25,
 'Mint cotton T-shirt', '/images/demo/tee-mint.png'),
('Chuột không dây', 'DEMO-MOUSE-MINT', 'Điện tử', 'Tech Corner', 219000, 12,
 'Wireless mouse', '/images/demo/mouse-mint.png');

SELECT * FROM search_sample ORDER BY price;
ROLLBACK;
