"""Isolated integration checks for operations, permission revocation and returns."""
from test_step3 import call, login, register
import base64
from pathlib import Path

admin=login("admin")["token"]
seller=login("seller")["token"]
buyer=register("opsbuyer")

def post(path,token,data,status=204):
    return call("POST",path,token,data,status)

def get(path,token=admin):
    return call("GET",path,token)

assert "users" in get("admin/permissions")
register("delegated")
email="delegated@example.invalid"
post("admin/access",admin,dict(email=email,grants=["products","products"]))
delegated=login("delegated")["token"]
assert get("admin/permissions",delegated)==["products"]
get("admin/products",delegated)
members=get("admin/access")
assert not any(m["email"]=="admin@example.invalid" for m in members)
account=next(m for m in members if m["email"]==email)
assert account["grants"]==["products"] and account["groupName"] is None
remove="admin/access/"+account["id"]
call("GET","admin/access",delegated,expect=403)
call("DELETE",remove,delegated,expect=403)
post("admin/access",delegated,dict(email=email,grants=["users"]),403)
post("admin/access",admin,dict(email=email,grants=["SUPER_ADMIN"]),400)
post("admin/access",admin,dict(email="admin@example.invalid",grants=[]),400)
post("admin/access",admin,dict(email=email,grants=["reports"]))
call("GET","admin/products",delegated,expect=403)
get("admin/dashboard",delegated)
call("DELETE",remove,admin,expect=204)
call("GET","admin/permissions",delegated,expect=403)
call("GET","admin/dashboard",delegated,expect=403)
assert "ADMIN" not in login("delegated")["roles"]
assert any(log["action"]=="REVOKE_ADMIN" for log in get("admin/audit-logs"))
uid=next(u["id"] for u in get("admin/users?q=opsbuyer") if u["name"]=="opsbuyer@example.invalid")
assert get("admin/users/"+uid)["devices"]
assert get("admin/audit-logs?page=1") is not None
post("admin/settings",admin,dict(fee=5,returnDays=7,confirmDays=3))
assert get("admin/settings")["fee"]==5
post("admin/groups",admin,dict(name="Support",grants=["categories"]))
register("opsstaff")
post("admin/access",admin,dict(email="opsstaff@example.invalid",groupName="Support"))
staff=login("opsstaff")["token"]
call("GET","admin/users",staff,expect=403)
call("GET","admin/audit-logs",staff,expect=403)
cat=dict(id="00000000-0000-0000-0000-000000000000",name="Ops",slug="ops",attributes="Brand")
post("admin/categories",staff,cat)
cid=next(x["id"] for x in get("admin/categories",staff) if x["slug"]=="ops")
post("admin/categories",staff,dict(cat,id=cid,parentId=cid),409)
post("admin/categories/"+cid+"/delete",staff,{})
post("admin/groups",admin,dict(name="Support",grants=[]))
call("GET","admin/categories",staff,expect=403)
print("PASS: permissions, revocation, settings and category cycle guard.",flush=True)
post("seller/vouchers",seller,dict(code="OPS10",value=10,minimum=0,uses=1,start="2020-01-01",end="2099-01-01",percent=True))
category=get("seller/categories",seller)[0]["id"]
product=post("seller/products",seller,dict(name="Ops test",categoryId=category,imageUrl="/images/demo/tee-mint.jpg",
    variants=[dict(sku="OPS-01",stockQuantity=10,price=100000,attributes='{"Color":"Blue"}')]),201)
vid=get("products/"+product["id"])["productVariants"][0]["id"]
post("cart/items",buyer,dict(variantId=vid,quantity=1))
call("PUT","cart/items/"+vid,buyer,dict(variantId=vid,quantity=2),204)
saved=post("account/addresses",buyer,dict(recipientName="Ops",phone="0901234567",province="City",district="North",ward="One",detailAddress="Test",isDefault=True),201)
address=dict(addressId=saved["id"],recipientName="Ops",phone="0901234567",detailAddress="Test",voucher="OPS10",selected=[vid],delivery="EXPRESS")
assert post("orders/quote",buyer,address,200)["total"]==215000
assert get("cart",buyer)["quantity"]==2
group=post("orders/checkout",buyer,address,200)
assert group["total"]==215000,group
order=get("orders/my-orders",buyer)[0]
oid=order["id"]
call("DELETE","account/addresses/"+saved["id"],buyer,expect=409)
post("cart/items",buyer,dict(variantId=vid,quantity=1))
post("orders/checkout",buyer,address,409)
for status in ("CONFIRMED","READY_FOR_PICKUP","SHIPPING","DELIVERED"):
    call("PUT","seller/orders/"+oid+"/status",seller,dict(status=status),204)
    if status=="READY_FOR_PICKUP":post("seller/tracking/"+oid,seller,dict(status="Carrier-123"))
tracked=get("orders/my-orders",buyer)[0]
assert tracked["tracking"]=="Carrier-123" and tracked["canReturn"]
print("PASS: quantity, checkout totals, voucher exhaustion and tracking.",flush=True)
proof="data:image/jpeg;base64,"+base64.b64encode((Path(__file__).resolve().parents[1]/"Marketplace.WebAPI/wwwroot/images/demo/tee-mint.jpg").read_bytes()).decode()
post("returns/"+oid,buyer,dict(status=proof,reason="Damaged"))
ticket=next(r for r in get("returns/seller",seller) if r["orderId"]==oid)
post("seller/returns/"+ticket["id"],seller,dict(note="Escalate",amount=0))
post("admin/returns/"+ticket["id"],staff,dict(note="Forbidden",amount=50000),403)
post("admin/returns/"+ticket["id"],admin,dict(note="Partial",amount=50000))
post("admin/returns/"+ticket["id"],admin,dict(note="Duplicate",amount=50000),409)
assert get("returns/buyer",buyer)[0]["refund"]==50000
assert get("notifications",buyer)
print("PASS: escalation, partial decision, finality and notifications.")

# A second purchase validates review ownership and the single-edit rule.
post("orders/checkout",buyer,dict(address,voucher=None),200)
new=next(o for o in get("orders/my-orders",buyer) if o["status"]=="PENDING")
for state in ("CONFIRMED","READY_FOR_PICKUP","SHIPPING","DELIVERED"):
    call("PUT","seller/orders/"+new["id"]+"/status",seller,dict(status=state),204)
call("PUT","orders/"+new["id"]+"/confirm-delivery",buyer,expect=204)
review=dict(orderItemId=new["items"][0]["orderItemId"],rating=4,comment="Verified")
post("reviews",buyer,review,201)
call("PUT","reviews",staff,review,404)
call("PUT","reviews",buyer,dict(review,rating=5),204)
call("PUT","reviews",buyer,review,409)
assert not next(o for o in get("orders/my-orders",buyer) if o["id"]==new["id"])["items"][0]["editable"]
shop=get("products/"+product["id"])["shop"]["id"]
post("complaints/"+shop,buyer,dict(status="OPEN",reason="Sample report"))
report=next(r for r in get("admin/returns/complaints") if r["status"]=="Sample report")
post("admin/returns/complaints/"+report["id"],admin,dict(status="RESOLVED",reason="Reviewed"))
post("admin/returns/complaints/"+report["id"],admin,dict(status="RESOLVED",reason="Again"),409)
assert get("products?keyword=Ops&sort=sold&rating=4&minPrice=100&maxPrice=150000")
post("seller/vouchers",seller,dict(code="STOPME",value=10,minimum=0,uses=1,start="2020-01-01",end="2099-01-01",percent=True))
post("seller/vouchers/stop",seller,dict(status="STOPME"))
assert next(c for c in get("seller/vouchers",seller) if c["code"]=="STOPME")["uses"]==0
print("PASS: one-time review editing, ownership, report resolution, catalog filters and early voucher termination.")

from urllib.request import urlopen
from test_step3 import BASE
media=post("seller/products",seller,dict(name="Photo test",categoryId=category,imageUrl=proof,
    variants=[dict(sku="OPS-02",stockQuantity=2,price=250000,attributes='{"Brand":"Northwind"}')]),201)
matches=get("products?brand=northwind")
assert get("products/search?keyword=THWin&sortBy=price_desc")["items"][0]["brand"] == "Northwind"
assert any(p["id"] == media["id"] for p in get("products/suggestions?q=northw"))
image=next(p["imageUrl"] for p in matches if p["id"]==media["id"])
assert urlopen(BASE+image,timeout=15).read()==base64.b64decode(proof.split(",")[1])
post("seller/register-shop",buyer,dict(name="Ops application",businessType="Company",warehouse="Street",
    documentNumber="COMPANY2026",bank="Test 001234",accepted=True,document=proof),201)
pending=next(s for s in get("admin/shops/pending") if s["name"]=="Ops application")
call("PUT","admin/shops/"+pending["id"]+"/reject",admin,dict(status="REJECTED"),400)
call("PUT","admin/shops/"+pending["id"]+"/reject",admin,dict(status="REJECTED",reason="Incorrect form"),204)
assert any(n["content"]=="Incorrect form" for n in get("notifications",buyer))
post("seller/register-shop",buyer,dict(name="Ops application",businessType="Company",warehouse="Street",
    documentNumber="COMPANY2026",bank="Test 001234",accepted=True,document=proof),201)
register("locked-ops")
for pwd in ["wrong"]*5+["Marketplace123!"]:
    call("POST","auth/login",data=dict(email="locked-ops@example.invalid",password=pwd),expect=401)
print("PASS: address guard, uploaded media, brand filter, rejection and resubmission, login lockout.")
