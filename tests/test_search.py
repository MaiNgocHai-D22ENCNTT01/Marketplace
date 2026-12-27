"""Run against the isolated demo catalog created by run_postgres.py."""
from urllib.parse import urlencode, quote
from test_step3 import call


def search(**filters):
    return call("GET", "products/search?" + urlencode(filters))


first = search(limit=5, sortBy="price_asc")
assert search(keyword="DISC-")["total"] == 227
assert search(category="may anh va ong kinh")["total"] == 9
assert search(category="Running Shoes", brand="Active Life")["total"] == 5
assert search(keyword="xe dap")["total"] >= 8
second = search(limit=5, page=2, sortBy="price_asc")
assert first["total"] == second["total"] > 5
assert first["totalPages"] == (first["total"] + 4) // 5
rows = first["items"] + second["items"]
assert len({p["id"] for p in rows}) == 10
assert [p["price"] for p in rows] == sorted(p["price"] for p in rows)
assert search(page=999)["items"] == []
assert search(keyword="ao thun") == search(keyword="ÁO THUN")
assert search(keyword="ao thun")["total"] > 0
assert search(keyword="dien tu") == search(keyword="electronics")
assert search(keyword="CHUOT KHONG DAY")["total"] > 0
result = search(keyword="MoUsE-Mi", category="dien-tu", minPrice=219000, maxPrice=219000, sortBy="newest")
assert result["total"] == 1
item = result["items"][0]
assert item["sku"] == "DEMO-MOUSE-MINT" and item["stock"] > 0
assert item["thumbnail_url"] and item["description"] and "brand" in item
assert search(keyword="mouse-mi", maxPrice=218999)["total"] == 0
assert call("GET", "products/suggestions?q=" + quote("mouse-mi"))[0]["id"] == item["id"]
assert call("GET", "products?page=1&limit=2")["limit"] == 2
for term in ("%", "_", "' OR 1=1 --", "not-a-real-product"):
    assert search(keyword=term)["total"] == 0
for bad in ("page=0", "limit=101", "minPrice=-1", "minPrice=4&maxPrice=2",
            "sortBy=typo", "rating=6", "keyword=" + "x"*257, "maxPrice=oops"):
    call("GET", "products/search?" + bad, expect=400)
print("PASS: catalog pagination, aliases, SKU, price boundaries, literal matching and validation.")
