"""Package verified DummyJSON images and vectors for the original demo shops only."""
import gzip
import json
from pathlib import Path

from import_real_data import CATEGORIES, CATEGORY_SLUGS, uid

SHOPS = {
    "groceries": "403238ed-3663-b9e4-68b6-129212c3a15a",
    "kitchen-accessories": "6664cf60-e27d-199a-99fd-5a5d4e56b063",
    "smartphones": "a6b18170-b25e-94fd-4049-893b3904d000",
    "mobile-accessories": "a6b18170-b25e-94fd-4049-893b3904d000",
    "sports-accessories": "3f02a4d8-2dac-26da-b613-f4788d3feb5e",
}


def package(catalog):
    rows = []
    for product, images, price in catalog:
        source = str(product["id"])
        category = product["category"]
        title = product["title"]
        options = [{"Edition": "Standard"}]
        if category == "smartphones":
            options = [{"Color": "Black"}, {"Color": "Silver"}]
        stock = max(len(options), int(product["stock"]))
        rows.append(dict(
            id=uid("product/" + source), shop_id=SHOPS[category],
            slug=CATEGORY_SLUGS[CATEGORIES[category]], title=title, price=int(price),
            description=product["description"] + "\n[DEMO DATA] Source — DummyJSON. Prices, options and stock are simulated.",
            variants=[dict(id=uid(f"variant/{source}/{n}"), sku=f"REAL-DJ-{source}-{n+1}",
                           attributes=attributes, stock=stock // len(options) + (n < stock % len(options)))
                      for n, attributes in enumerate(options)],
            photos=[dict(id=uid(f"image/{source}/{n}"), url=url, main=n == 0,
                         vector=json.dumps([round(x, 8) for x in json.loads(vector)], separators=(",", ":")))
                    for n, (url, vector) in enumerate(images)]))
    if len(rows) != 74 or len({row["id"] for row in rows}) != len(rows):
        raise ValueError("Expected the 74 distinct additional catalog items")
    path = Path(__file__).resolve().parents[1] / "Marketplace.WebAPI/Seed/AdditionalProducts.json.gz"
    path.write_bytes(gzip.compress(json.dumps(rows, separators=(",", ":")).encode(), mtime=0))
    return rows


if __name__ == "__main__":
    from decimal import Decimal
    from types import SimpleNamespace
    from import_real_data import ROOT, prepare_catalog

    ids = {*range(22, 43), *range(54, 78), *range(105, 113), *range(127, 137), *range(143, 154)}
    args = SimpleNamespace(cache=ROOT / "real_data_cache", webroot=ROOT.parent / "Marketplace.WebAPI/wwwroot",
                           offline=True, refresh=False, max_images=4, limit=0, usd_vnd=Decimal(25000))
    package(sorted((row for row in prepare_catalog(args) if row[0]["id"] in ids), key=lambda row: str(row[0]["id"]) + "/"))
