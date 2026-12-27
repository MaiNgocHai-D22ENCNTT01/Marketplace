"""Run from run_postgres.py --deadlines in its disposable local database only."""
from test_step3 import call,login,register
from pathlib import Path
from uuid import UUID
import subprocess,os,base64,time
assert os.environ["PGHOST"]=="127.0.0.1" and os.environ["WEBSITE_INSTANCE_ID"]=="isolated"
def sql(text):
    return subprocess.check_output([os.environ["TEST_PSQL"],"-XAt","-v","ON_ERROR_STOP=1","-c",text],text=True).strip()
seller=login("seller")["token"]
buyer=register("deadline-buyer")
product=next(p for p in call("GET","seller/products",seller) if p["data"]["name"]=="Ops test")
vid=product["data"]["variants"][0]["id"]
def order(deliver):
    call("POST","cart/items",buyer,dict(variantId=vid,quantity=1),204)
    g=call("POST","orders/checkout",buyer,dict(recipientName="Clock",phone="0900000000",detailAddress="Check"))
    oid=next(o["id"] for o in call("GET","orders/my-orders",buyer) if o["orderGroupId"]==g["orderGroupId"])
    if deliver:
        for s in ("CONFIRMED","SHIPPING","DELIVERED"):
            call("PUT",f"seller/orders/{oid}/status",seller,dict(status=s),204)
    return str(UUID(oid))
late=order(False)
received=order(True)
dispute=order(True)
proof="data:image/jpeg;base64,"+base64.b64encode((Path(__file__).resolve().parents[1]/"Marketplace.WebAPI/wwwroot/images/demo/tee-mint.jpg").read_bytes()).decode()
call("POST","returns/"+dispute,buyer,dict(status=proof,reason="Test"),204)
sql(f"""UPDATE orders SET created_at=created_at-interval '5 days' WHERE id='{late}';
        UPDATE orders SET delivered_at=now()-interval '5 days' WHERE id='{received}';
        UPDATE return_refund_requests SET created_at=created_at-interval '5 days' WHERE order_id='{dispute}';""")
for _ in range(20):
    states={o["id"]:o["status"] for o in call("GET","orders/my-orders",buyer)}
    if states=={late:"CANCELLED",received:"COMPLETED",dispute:"RETURNED"}: break
    time.sleep(1)
else: raise AssertionError(states)
assert sql(f"SELECT status FROM return_refund_requests WHERE order_id='{dispute}'")=="APPROVED"
assert sql(f"SELECT penalties FROM shops JOIN orders ON orders.shop_id=shops.id WHERE orders.id='{late}'")=="1"
print("PASS: seller timeout, one penalty, auto-completion and overdue return approval.")
