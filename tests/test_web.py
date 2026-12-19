"""Exercise the rendered MVC forms with session cookies and antiforgery tokens."""
import html
import os
import re
from http.cookiejar import CookieJar
from urllib.parse import urlencode
from urllib.request import build_opener, HTTPCookieProcessor

base = os.environ["MARKETPLACE_TEST_WEB"]
guest = build_opener()
def visit(path):
    return html.unescape(guest.open(base + path, timeout=20).read().decode())
catalog = visit("/?minPrice=1&sort=price_asc")
assert 'class="catalog-tools"' in catalog and 'class="mobile-dock"' in catalog
assert 'name="minPrice" class="form-control" value="1"' in catalog
assert 'minPrice=1&industry=' in catalog
assert 'class="product-card"' in catalog
next_catalog = re.search(r'href="([^"]+)" aria-label="Next page"', catalog)
if next_catalog:
    assert 'minPrice=1' in next_catalog[1] and 'page=2' in next_catalog[1]
    assert 'aria-current="page">2</a>' in visit(next_catalog[1].split("#")[0])
assert 'email verification is offline' in visit("/Account/Reset")
filtered = visit("/?keyword=ao%20thun&industry=Fashion&sort=newest&limit=2")
assert "Crew Neck T-Shirt" in filtered and 'value="newest" selected' in filtered
empty = visit("/?keyword=ao%20thun&industry=Electronics")
assert "No products found" in empty and "Other products you might like" in empty
assert 'class="product-card"' not in empty.split("Other products you might like")[0]
assert "No products found" in visit("/?keyword=no-such-sku-99999")
assert "Check the price range" in visit("/?minPrice=4&maxPrice=2")
assert "Wireless Mouse" in visit("/Products/Suggestions?q=MoUsE-Mi")
home = visit("/?keyword=polo")
shop_link = re.search(r'href="(/Shops/Detail/[0-9a-f-]+)"', home)[1]
store = visit(shop_link + "?sort=price_desc")
assert "Fabric Studio" in store and "Active" in store and "Member since" in store
next_page = re.search(r'href="([^"]+)"[^>]*>Next', store)[1]
assert "sort=price_desc" in next_page and "Page 2 /" in visit(next_page)
assert 'class="product-card"' not in visit(shop_link + "?keyword=doesnotmatch")
for account, path, marker in (("admin","Admin","Admin activity log"),("seller","Seller","Best sellers"),
                              ("buyer","Orders","Open a shop")):
    browser = build_opener(HTTPCookieProcessor(CookieJar()))
    def page(path, data=None):
        with browser.open(base + "/" + path, None if data is None else urlencode(data).encode(), timeout=15) as response:
            return html.unescape(response.read().decode())
    def token(html):
        return re.search(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"', html)[1]
    if account == "buyer":
        retry = page("Account/Login", dict(email="buyer@example.invalid", password="bad-password",
                     returnUrl="/Orders", __RequestVerificationToken=token(page("Account/Login"))))
        assert 'value="/Orders"' in retry and 'value="buyer@example.invalid"' in retry
        assert "bad-password" not in retry and "Check your email and password" in retry
        assert "expired or is invalid" in page("Account/SocialCallback/Google?state=invalid")
    destination = page("Account/Login", dict(returnUrl="/Orders" if account=="buyer" else "https://example.invalid/", email=account + "@example.invalid",password="Marketplace123!",
                               __RequestVerificationToken=token(page("Account/Login"))))
    if account=="buyer": assert marker in destination
    rendered=page(path)
    assert marker in rendered, (account,path,re.findall(r'role="status">([^<]+)',rendered),re.findall(r'<h1.*?>(.*?)</h1>',rendered))
    if account == "seller":
        assert 'class="shop-tools"' in rendered and 'data-metric="revenue"' in rendered
        assert 'data-metric="units"' in rendered and 'id="shop-products"' in rendered
        daily = re.findall(r'data-day="([0-9-]+)" data-units="([0-9]+)" data-revenue="([0-9.]+)"',rendered)
        assert len(daily)==30 and daily==sorted(daily)
        assert any(int(units)>0 and float(revenue)>0 for _,units,revenue in daily)
    for route,expected in {"admin":[("Index?scope=settings","Platform settings"),("Index?scope=access","Grant admin access"),("Index?scope=categories","New category"),("Report?scope=admin","Sales report")],
                           "buyer":[("Index?scope=inbox","Notifications"),("Returns?scope=buyer","Returns and disputes")],
                           "seller":[("Index?scope=seller","Shop vouchers"),("Report?scope=seller","Sales report")]}[account]:
        assert expected in page("Operations/"+route),route
    if account in ("admin","seller"):
        import io,zipfile,xml.etree.ElementTree as ET
        with browser.open(base+"/Operations/Report?scope="+account+"&excel=true",timeout=20) as result:
            with zipfile.ZipFile(io.BytesIO(result.read())) as book:
                for part in book.namelist(): ET.fromstring(book.read(part))
                sheet=ET.fromstring(book.read("xl/worksheets/sheet1.xml"))
                rows=sheet.findall(".//{*}row")
                assert len(rows)==8 and len(rows[0])==(7 if account=="admin" else 6)
    if account == "admin":
        assert 'id="admin-trends"' in rendered and rendered.count("data-day=")==30
        assert 'class="record-actions"' not in rendered
        users = page("Admin?section=users&q=buyer&status=ACTIVE")
        assert "buyer@example.invalid" in users and 'data-operation="Lock"' in users
        products = page("Admin?section=products")
        assert 'data-operation="Ban"' in products and "Page 1 of" in products
        assert "No matches" in page("Admin?section=products&q=unmatchable987654321")
        assert "Shop approvals" in page("Admin?section=shops")
        assert "Admin activity log" in page("Admin?section=audit")
        reviews = page("Admin/Reviews")
        action = re.search(r'action="([^"]*/Admin/ReviewStatus/[^"]+)"', reviews)[1].lstrip("/")
        page(action, dict(hidden="false", page=1, __RequestVerificationToken=token(reviews)))
        hidden = page("Admin/Reviews?hidden=true")
        assert "/" + action in hidden
        page(action, dict(hidden="true", page=1, __RequestVerificationToken=token(hidden)))
    if account == "buyer":
        orders = page("Orders")
        assert 'id="order-query"' in orders and 'data-filter="shipping"' in orders
        assert 'class="purchase-photo"' in orders and 'class="purchase-detail"' in orders
        assert orders.count('name="DocumentNumber"') == 1
        assert 'id="order-confirm"' in orders and 'data-group=' in orders
        assert 'class="purchase-lines"' in orders and 'Order total' in orders
        assert 'name="comment" maxlength="1000"' in orders
        item = re.search(r'data-review-item="([^"]+)"', orders)[1]
        reviewed = page("Orders/Review", dict(orderItemId=item, rating=4, comment="á"*1000,
                        __RequestVerificationToken=token(orders)))
        assert item not in re.findall(r'data-review-item="([^"]+)"', reviewed) and "Reviewed" in reviewed
        from test_step3 import call
        mint = next(p for p in call("GET","products") if p["name"] == "Crew Neck T-Shirt – Mint")
        detail_path = "Products/Detail/" + mint["id"]
        preview = page(detail_path + "?withComment=true")
        assert "I am 165 cm" in preview and "Seller reply" in preview and "review-avatar" in preview
        assert "With comments" in preview and "The color is slightly" not in page(detail_path + "?rating=5")
        suggestions = page("Products/Suggestions?q=crew+neck")
        detail_url = re.search(r'href="([^"]*/Products/Detail/[^"]+)"', suggestions, re.I)[1]
        assert "<img" in suggestions and "₫" in suggestions
        detail = page(detail_url.lstrip("/"))
        assert shop_link in detail and ">View shop</a>" in detail
        assert "Customer reviews" in detail and '<progress max="100"' in detail
        chat_url = re.search(r'href="([^"]*/Chat[^"]*)"[^>]*>\s*(?:<i[^>]*></i>\s*)?Chat with seller', detail)[1]
        chat = page(chat_url.lstrip("/"))
        assert 'id="attachment"' in chat and 'id="compose"' in chat
        assert 'signalr.min.js' in chat and 'data-product=""' not in chat
        assert '"token"' in page("Chat/Token", dict(__RequestVerificationToken=token(chat)))
        toggle_url = re.search(r'<form[^>]+class="wish-form"[^>]+action="([^"]+)"', detail)[1]
        def toggle_from(markup):
            return page(toggle_url.lstrip("/"), dict(returnUrl="/Wishlists",
                        __RequestVerificationToken=token(markup)))
        liked = toggle_from(detail)
        assert 'aria-pressed="true"' in liked and "bi-heart-fill" in liked
        assert 'aria-pressed="true"' in page(detail_url.lstrip("/"))
        assert 'class="wish-form"' not in toggle_from(liked)
    if account == "seller":
        reviews = page("Seller/Reviews")
        action = re.search(r'action="([^"]*/Seller/Reply/[^"]+)"', reviews)[1]
        saved = page(action.lstrip("/"), dict(reply="MVC seller reply", page=1, __RequestVerificationToken=token(reviews)))
        assert "MVC seller reply" in saved
        form = page("Seller/Edit")
        category = re.search(r'<option value="([0-9a-f-]{36})"', form)[1]
        result = page("Seller/Save", {"Product.Name":"MVC-created","Product.CategoryId":category,
            "Product.Description":"MVC test","Product.ImageUrl":"/images/demo/tee-mint.png",
            "Product.Variants[0].Sku":"MVC-SKU","Product.Variants[0].Price":"1100",
            "Product.Variants[0].StockQuantity":"3","__RequestVerificationToken":token(form)})
        assert "MVC-created" in result and "Product saved." in result, result[-3000:]
print("PASS: MVC logins, role pages, JWT session and seller product form.")

# Scoped admin accounts must not see super-admin tools or access their sections directly.
def check_admin_access():
    from test_step3 import register, login, call, PASSWORD
    from urllib.error import HTTPError
    token = login("admin")["token"]
    register("cataloghelper")
    call("POST","admin/groups",token,{"name":"Catalog helpers","grants":["products"]},204)
    call("POST","admin/access",token,{"email":"cataloghelper@example.invalid","groupName":"Catalog helpers"},204)
    client=build_opener(HTTPCookieProcessor(CookieJar()))
    login_url=base+"/Account/Login"
    form=client.open(login_url).read().decode()
    csrf=re.search(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"',form)[1]
    body=urlencode(dict(email="cataloghelper@example.invalid",password=PASSWORD,
        __RequestVerificationToken=csrf,returnUrl="/Admin")).encode()
    overview=client.open(login_url,body).read().decode()
    assert 'section=products' in overview and 'section=users' not in overview
    assert 'section=audit' not in overview and 'id="admin-trends"' not in overview
    assert 'Moderate products' in client.open(base+"/Admin?section=products").read().decode()
    for denied in ("audit","users","shops"):
        try:
            client.open(base+"/Admin?section="+denied)
        except HTTPError as error:
            assert error.code==403
        else:
            raise AssertionError("Unexpected access to "+denied)
    print("PASS: scoped admin navigation and direct section authorization.")

check_admin_access()
