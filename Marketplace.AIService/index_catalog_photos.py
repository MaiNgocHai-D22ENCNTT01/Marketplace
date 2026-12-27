"""Package search vectors for the bundled photographs without contacting external services."""
import gzip
import json
import uuid
from pathlib import Path

import numpy as np
from PIL import Image
from inference import predict, prepare

API = Path(__file__).resolve().parents[1] / "Marketplace.WebAPI"
ROOT = API / "wwwroot"


def index():
    manifest = json.loads((API / "Seed/PhotoSources.json").read_text(encoding="utf-8"))
    rows = []
    for url in sorted(manifest):
        path = ROOT / url.lstrip("/")
        if path.parent.name == "demo":
            product_id = None
            previous = url.removesuffix(".jpg") + ".png"
        else:
            number = int(path.stem)
            product_id = str(uuid.uuid5(uuid.NAMESPACE_URL, f"marketplace/import-real/v1/product/{number}"))
            previous = f"/images/real/dummyjson-{number}-%.jpg"
        with Image.open(path) as image:
            assert image.format == "JPEG" and min(image.size) >= 256, path
            vector = predict([prepare(image.convert("RGB"))])[0][0]
        assert vector.shape == (1024,) and abs(float(np.linalg.norm(vector)) - 1) < .001
        rows.append(dict(product_id=product_id, previous_url=previous, url=url,
                         embedding=json.dumps(vector.tolist(), separators=(",", ":"))))
    payload = json.dumps(rows, separators=(",", ":")).encode()
    (API / "Seed/PhotoIndex.json.gz").write_bytes(gzip.compress(payload, mtime=0))
    print(f"Indexed {len(rows)} photos.")


if __name__ == "__main__":
    index()
