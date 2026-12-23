"""Run using python tests/run_postgres.py --vnpay. No requests go to VNPAY."""
from test_step3 import call, login, register
from urllib.parse import urlsplit, parse_qsl, urlencode
from urllib.request import urlopen
from concurrent.futures import ThreadPoolExecutor
from uuid import UUID
import hmac, os, json, subprocess, time

assert os.environ["WEBSITE_INSTANCE_ID"] == "isolated" and os.environ["PGHOST"] == "127.0.0.1"
seller = login("seller")["token"]
buyer = register("vnpbuyer")
key = os.environ["VnPay__HashSecret"].encode()
web = os.environ["MARKETPLACE_TEST_WEB"]
category = call("GET","seller/categories",seller)[0]["id"]
pid = call("POST","seller/products",seller,dict(name="Payment test",categoryId=category,
    imageUrl="/images/demo/tee-mint.png",variants=[dict(sku="PAY-01",stockQuantity=10,
    price=100000,attributes='{"Color":"Blue"}')]),201)["id"]

def variant():
    return call("GET","products/"+pid)["productVariants"][0]

def sign(fields):
    data = urlencode(sorted(fields.items()))
    return hmac.digest(key,data.encode(),"sha512").hex()

def checkout(method="VNPAY", voucher=None):
    call("POST","cart/items",buyer,dict(variantId=variant()["id"],quantity=1),204)
    address = dict(recipientName="Buyer",phone="0901234567",detailAddress="Test",method=method,voucher=voucher)
    quote = call("POST","orders/quote",buyer,address)
    assert not quote.get("paymentUrl")
    order = call("POST","orders/checkout",buyer,address)
    assert order["total"] == quote["total"]
    if method == "COD":
        assert not order.get("paymentUrl")
        return
    link = urlsplit(order["paymentUrl"])
    assert link.hostname == "sandbox.vnpayment.vn"
    fields = dict(parse_qsl(link.query))
    assert fields.pop("vnp_SecureHash") == sign(fields)
    assert fields["vnp_Amount"] == str(int(order["total"]*100))
    assert fields["vnp_TxnRef"] == UUID(order["orderGroupId"]).hex
    return dict(vnp_TmnCode="TEST0001",vnp_TxnRef=fields["vnp_TxnRef"],vnp_Amount=fields["vnp_Amount"],
                vnp_ResponseCode="00",vnp_TransactionStatus="00",vnp_TransactionNo="12345678")

def history():
    return next(o for o in call("GET","orders/my-orders",buyer) if UUID(o["orderGroupId"]).hex==fields["vnp_TxnRef"])

def notify(data,signature=None):
    with urlopen(web+"/payments/vnpay/ipn?"+urlencode(dict(data,vnp_SecureHash=signature or sign(data))),timeout=12) as r:
        return json.load(r)["RspCode"]

print("Checking VNPAY checkout",flush=True)
assert call("GET","cart",buyer)["vnPayAvailable"]
fields = checkout()
assert variant()["stockQuantity"] == 9, "Checkout stock"
path = "seller/orders/"+history()["id"]+"/status"
assert history()["id"] not in {o["id"] for o in call("GET","seller/orders",seller)}
call("PUT",path,seller,dict(status="CONFIRMED"),409)
assert notify(fields,"0"*128)=="97"
assert notify(dict(fields,vnp_Amount="1"))=="04"
assert notify(dict(fields,vnp_TmnCode="TEST0002"))=="97"
query = urlencode(dict(fields,vnp_SecureHash=sign(fields)))
assert call("GET","payments/vnpay/return?"+query)["state"]=="UNPAID"
with ThreadPoolExecutor(2) as pool:
    assert sorted(pool.map(notify,[fields,fields]))==["00","02"]
assert history()["payment"]=="PAID"
call("PUT",path,seller,dict(status="CONFIRMED"),204)
call("POST","seller/vouchers",seller,dict(code="VNTEST10",value=10,minimum=0,uses=1,
    start="2020-01-01",end="2099-01-01",percent=True),204)
fields = checkout(voucher="VNTEST10")
assert fields["vnp_Amount"]=="9000000"
failed = dict(fields,vnp_ResponseCode="24",vnp_TransactionStatus="02")
assert notify(failed)=="00" and notify(failed)=="02"
assert history()["status"]=="CANCELLED" and history()["payment"]=="FAILED"
assert variant()["stockQuantity"]==9
print("Checking expiry",flush=True)
fields = checkout(voucher="VNTEST10")
group = UUID(fields["vnp_TxnRef"])
subprocess.run([os.environ["TEST_PSQL"],"-XAt","-c",
    f"UPDATE order_groups SET created_at=created_at-interval '1 hour' WHERE id='{group}'"],check=True)
for _ in range(15):
    if history()["status"]=="CANCELLED": break
    time.sleep(1)
assert history()["status"]=="CANCELLED" and variant()["stockQuantity"]==9, "Expiry did not restore inventory"
assert notify(fields)=="02"
checkout("COD",voucher="VNTEST10")
print("PASS: VNPAY signature, amount, merchant, return, IPN concurrency, seller guard, failure, expiry, stock, voucher and COD")

# Submit the real MVC checkout form, but intercept the external redirect.
import re
from urllib.request import build_opener, HTTPCookieProcessor, HTTPRedirectHandler
from urllib.error import HTTPError
from test_step3 import PASSWORD

class LocalOnly(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if not newurl.startswith(web+"/"):
            return None
        return super().redirect_request(req,fp,code,msg,headers,newurl)

browser = build_opener(HTTPCookieProcessor(),LocalOnly())
def form_token(path):
    with browser.open(web+path,timeout=20) as response:
        page = response.read().decode()
    if path=="/Cart":
        assert 'value="VNPAY">VNPAY (Sandbox)' in page
    return re.search(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"',page)[1]

call("POST","cart/items",buyer,dict(variantId=variant()["id"],quantity=1),204)
browser.open(web+"/Account/Login",urlencode(dict(email="vnpbuyer@example.invalid",password=PASSWORD,
    returnUrl="/Orders",__RequestVerificationToken=form_token("/Account/Login"))).encode(),timeout=20).close()
try:
    browser.open(web+"/Cart/Checkout",urlencode(dict(RecipientName="Buyer",Phone="0901234567",
        DetailAddress="Test",Method="VNPAY",Delivery="STANDARD",Selected=variant()["id"],
        __RequestVerificationToken=form_token("/Cart"))).encode(),timeout=20)
    raise AssertionError("Expected sandbox redirect")
except HTTPError as exc:
    assert exc.code==302 and urlsplit(exc.headers["Location"]).hostname=="sandbox.vnpayment.vn",exc
print("PASS: MVC login, VNPAY option and redirect")
