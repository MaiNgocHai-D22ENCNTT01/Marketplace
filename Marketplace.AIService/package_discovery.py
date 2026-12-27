"""Rebuild Discovery.json.gz offline from bundled JPEGs and their source manifest."""
import gzip
import json
import re
import uuid
from pathlib import Path

from main import embedding

API = Path(__file__).resolve().parents[1] / "Marketplace.WebAPI"
SEED = API / "Seed"
SHOPS = {
    "Fabric Studio": "e56d5d27-3b8b-ea2a-b1b2-e1f30e12fcc6",
    "City Store": "403238ed-3663-b9e4-68b6-129212c3a15a",
    "Tech Corner": "a6b18170-b25e-94fd-4049-893b3904d000",
    "Oak House": "6664cf60-e27d-199a-99fd-5a5d4e56b063",
    "Paper Corner": "8c7bd21e-d699-0bcd-2ba5-9584143de481",
    "Active Life": "3f02a4d8-2dac-26da-b613-f4788d3feb5e",
}
SIZES = {"Streetwear": ["S", "M", "L", "XL"], "Running Shoes": ["38", "39", "40", "41", "42"]}


def uid(key):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "marketplace/discovery/v1/" + key))


def slug(text):
    return re.sub("[^a-z0-9]+", "-", text.lower()).strip("-")


def package():
    rows = []
    groups = json.loads((SEED / "DiscoverySources.json").read_text(encoding="utf8"))
    labels = json.loads((SEED / "SearchLabels.json").read_text(encoding="utf8"))["Categories"]
    previous = json.loads((SEED / "PhotoSources.json").read_text(encoding="utf8"))
    sources = {photo["source"] for photo in previous.values()}
    for group in groups:
        category, shop = group["name"], group["shop"]
        assert labels[group["vi"]] == category
        for item in group["items"]:
            title = item["title"]
            assert item["source"] not in sources and item["price"] > 0, title
            sources.add(item["source"])
            key = slug(title)
            url = f"/images/discover/{key}.jpg"
            vector = embedding((API / "wwwroot" / url[1:]).read_bytes())
            assert len(vector) == 1024
            photo = dict(id=uid("photo/" + key), url=url, main=True,
                         vector=json.dumps(vector.tolist(), separators=(",", ":"), allow_nan=False))
            variants = []
            for size in SIZES.get(category, [""]):
                vid = uid(f"variant/{key}/{size}")
                attrs = {"Brand": shop}
                if size:
                    attrs["Size"] = size
                variants.append(dict(id=vid, sku="DISC-" + vid[:8].upper(), attributes=attrs,
                                     stock=5 + int(vid[:4], 16) % 36))
            rows.append(dict(id=uid("product/" + key), shop_id=SHOPS[shop], slug=slug(category),
                             category_id=uid("category/" + slug(category)), category=category,
                             title=title, description=title + ". " + group["details"],
                             price=item["price"], variants=variants, photos=[photo]))
    assert len({r["id"] for r in rows}) == len({r["photos"][0]["vector"] for r in rows}) == len(rows)
    variants = [v["sku"] for r in rows for v in r["variants"]]
    assert len(set(variants)) == len(variants)
    payload = json.dumps(rows, separators=(",", ":")).encode()
    (SEED / "Discovery.json.gz").write_bytes(gzip.compress(payload, mtime=0))
    print(len(rows), "products,", len(variants), "variants,", len(groups), "departments")


if __name__ == "__main__":
    package()
