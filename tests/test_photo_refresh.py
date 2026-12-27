"""Exercise the Render photo refresh using temporary tables only."""
import gzip
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "Marketplace.WebAPI"


def check_photos(db):
    with gzip.open(ROOT / "Seed/PhotoIndex.json.gz", "rt") as packed:
        data = packed.read()
    rows = json.loads(data)
    assert len({r["url"] for r in rows}) == 145
    assert len({r["embedding"] for r in rows}) == 145
    assert all((ROOT / "wwwroot" / r["url"][1:]).is_file() for r in rows)
    sql = (ROOT / "Seed/RefreshPhotos.sql").read_text(encoding="utf-8-sig")
    with db.cursor() as cur:
        cur.execute("""CREATE TEMP TABLE product_images(product_id uuid, is_primary bool, image_url text, feature_vector text);
            CREATE TEMP TABLE reviews(images text[]);
            CREATE TEMP TABLE originals AS SELECT * FROM json_to_recordset(%s::json)
                AS p(product_id uuid, previous_url text, url text, embedding text);
            INSERT INTO product_images SELECT product_id, true, replace(previous_url,'%%','sample'), null FROM originals;
            INSERT INTO product_images SELECT product_id, true, '/api/products/media/custom', 'keep' FROM originals;
            INSERT INTO reviews VALUES (ARRAY['/images/demo/tee-mint.png','/api/products/media/review']);""", (data,))
        for _ in range(2):
            cur.execute(sql.replace("@photos", "%s"), (data,))
            cur.execute("""SELECT count(*) FROM product_images i JOIN originals p
                        ON i.image_url=p.url AND i.feature_vector=p.embedding""")
            assert cur.fetchone()[0] == len(rows)
            cur.execute("SELECT count(*) FROM product_images WHERE image_url='/api/products/media/custom' AND feature_vector='keep'")
            assert cur.fetchone()[0] == len(rows)
            cur.execute("SELECT images FROM reviews")
            assert cur.fetchone()[0] == ['/images/demo/tee-mint.jpg','/api/products/media/review']
            cur.execute("DROP TABLE bundled_photos")
    db.rollback()
    print("PASS: photo URLs, embeddings, repeat update, review and seller images.")
