"""Check the storefront against a legacy API returning Vietnamese fixtures."""
import html
import json
import os
import socket
import subprocess
import tempfile
import threading
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path
from urllib.parse import quote
from urllib.request import urlopen
from uuid import uuid4

catalog = [
    ("Nước hoa", "Tiệm Phố", "Fragrances", "City Store"),
    ("Giày dép & Phụ kiện", "Góc Công Nghệ", "Footwear & Accessories", "Tech Corner"),
    ("Trang sức", "Góc Giấy", "Jewelry", "Paper Corner"),
    ("Kính mắt", "Studio Vải", "Eyewear", "Fabric Studio"),
]
rows = [dict(id=str(uuid4()), name=f"Item {i}", category=c, shopName=s,
             shopId=str(uuid4()), price=500000) for i, (c, s, _, _) in enumerate(catalog)]


class LegacyApi(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path.startswith("/api/products"):
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.end_headers()
            self.wfile.write(json.dumps(rows).encode())
        else:
            self.send_response(204)
            self.end_headers()


def run():
    web = Path(__file__).resolve().parents[1] / "Marketplace.WebClient"
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        url = f"http://127.0.0.1:{sock.getsockname()[1]}"
    with HTTPServer(("127.0.0.1", 0), LegacyApi) as api, tempfile.TemporaryDirectory() as tmp:
        threading.Thread(target=api.serve_forever, daemon=True).start()
        env = dict(os.environ, ApiBaseUrl=f"http://127.0.0.1:{api.server_port}/",
                   WEBSITE_INSTANCE_ID="isolated", HOME=tmp, LOCALAPPDATA=tmp)
        app = subprocess.Popen(["dotnet", "bin/Release/net8.0/Marketplace.WebClient.dll",
                                "--urls", url], cwd=web, env=env)
        try:
            for _ in range(40):
                try:
                    with urlopen(url + "/health/live", timeout=2):
                        break
                except OSError:
                    time.sleep(.2)
            def page(path):
                with urlopen(url + path, timeout=20) as r:
                    return html.unescape(r.read().decode())
            home = page("/")
            for category, shop, english, brand in catalog:
                assert category not in home and shop not in home
                assert home.count(english) >= 3 and home.count(brand) >= 2, english
                for query in (category, english):
                    filtered = page("/?industry=" + quote(query))
                    assert filtered.count('class="product-card"') == 1 and brand in filtered
            print("PASS: English categories, recommendations, shop labels and filters")
        finally:
            app.terminate()
            app.wait(timeout=15)
            api.shutdown()


if __name__ == "__main__":
    run()
