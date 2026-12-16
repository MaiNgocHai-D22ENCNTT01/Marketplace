"""Deterministic AI responses for run_postgres.py --threshold."""
import json
import re
import threading
from http.cookiejar import CookieJar
from http.server import BaseHTTPRequestHandler, HTTPServer
from urllib.request import build_opener, HTTPCookieProcessor, Request, urlopen


def start_stub(stack, env):
    class Handler(BaseHTTPRequestHandler):
        def do_POST(self):
            assert self.path == "/ai/visual-search"
            data = self.rfile.read(int(self.headers["Content-Length"]))
            scores = [.49999, .2] if b"all-low" in data else [.86, .50, .49999]
            matches = [dict(id=pid, similarityScore=s) for pid, s in zip(self.server.ids, scores)]
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.end_headers()
            self.wfile.write(json.dumps(dict(category="Test", confidence=.23, matches=matches)).encode())

        def do_GET(self):
            self.send_error(404)

    server = stack.enter_context(HTTPServer(("127.0.0.1", 0), Handler))
    env["AiBaseUrl"] = f"http://127.0.0.1:{server.server_port}/"
    env["VisualSearch__SearchInApi"] = "false"
    threading.Thread(target=server.serve_forever, daemon=True).start()
    stack.callback(server.shutdown)
    return server


def check_threshold(server, env):
    api = env["MARKETPLACE_TEST_API"]
    web = env["MARKETPLACE_TEST_WEB"]
    server.ids = [p["id"] for p in json.load(urlopen(api + "/api/products"))[:3]]
    browser = build_opener(HTTPCookieProcessor(CookieJar()))
    home = browser.open(web).read().decode()
    token = re.search(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"', home)[1]

    def upload(url, sample):
        field = '--part\r\nContent-Disposition: form-data; name="file"; filename="test.png"\r\n\r\n'
        form = ''.join(field + data + '\r\n' for data in sample.split('|')).removesuffix('\r\n') + '\r\n--part\r\nContent-Disposition: form-data; name="__RequestVerificationToken"\r\n\r\n'
        return browser.open(Request(url, (form + token + "\r\n--part--\r\n").encode(),
                                    headers={"Content-Type": "multipart/form-data; boundary=part"}))

    for sample, expected in [("mixed", [.86]), ("all-low", [])]:
        url = api + "/api/products/visual-search"
        for cache in ("MISS", "HIT"):
            response = upload(url, sample)
            assert response.headers["X-Visual-Cache"] == cache
            result = json.load(response)
            assert [hit["similarityScore"] for hit in result["products"]] == expected
            if not expected:
                assert result["category"] is None and result["confidence"] == 0
        page = upload(web + "/Products/Visual", sample).read().decode()
        assert page.count('class="product-card"') == len(expected)
        if expected:
            assert "86% match" in page and "50% match" not in page
        else:
            assert "No products found" in page and "Detected category" not in page
    two = upload(web + "/Products/Visual", "mixed|all-low").read().decode()
    assert two.count('class="visual-group"') == 2
    assert two.count('class="product-card"') == 1 and "No products found" in two
    both = upload(web + "/Products/Visual", "mixed|mixed2").read().decode()
    assert both.count('class="product-grid"') == 2 and both.count('86% match') == 2
    print("PASS: 49.999%, 50%, 86%, empty results, cache and MVC")
