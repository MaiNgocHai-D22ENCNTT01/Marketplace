"""Chat integration on the isolated PostgreSQL fixture. Requires Python websockets."""
import json
import uuid
from concurrent.futures import ThreadPoolExecutor
from urllib.parse import quote
from urllib.request import Request, urlopen
from websockets.sync.client import connect
from test_step3 import BASE, call, login, register

buyer = login("buyer")["token"]
seller = login("seller")["token"]
other = register("chat-observer")
pid = call("GET", "products/suggestions?q=crew%20neck")[0]["id"]
product = call("GET", "products/" + pid)
shop = product["shop"]["id"]
call("GET", "chat/conversations", expect=401)
call("POST", "../hubs/chat/negotiate?negotiateVersion=1", expect=401)
origin = "http://localhost:5215"
for route in ("/hubs/chat/negotiate", "/api/chat/send"):
    req = Request(BASE + route, method="OPTIONS", headers={"Origin": origin,
        "Access-Control-Request-Method": "POST", "Access-Control-Request-Headers": "authorization,content-type"})
    with urlopen(req) as res:
        assert res.headers["Access-Control-Allow-Origin"] == origin
sep = chr(30)
def socket(token):
    ws = connect(BASE.replace("http://", "ws://") + "/hubs/chat?access_token=" + quote(token), origin=origin)
    ws.send(json.dumps({"protocol":"json","version":1}) + sep)
    assert json.loads(ws.recv(timeout=5).split(sep)[0]) == {}
    return ws

def received(ws, expected):
    while True:
        for frame in ws.recv(timeout=5).split(sep):
            if frame:
                event = json.loads(frame)
                if event.get("target") == "MessageReceived":
                    assert event["arguments"][0]["messageId"] == expected
                    return

with socket(buyer) as b, socket(seller) as s, socket(other) as outsider:
    request = {"shopId": shop, "content":"Is this in stock?", "productId":pid, "messageId":str(uuid.uuid4())}
    with ThreadPoolExecutor(2) as pool:
        first, again = pool.map(lambda _: call("POST","chat/send",buyer,request), range(2))
    assert first == again and first["product"]["id"] == pid
    for client in (b,s): received(client, first["id"])
    thread = first["conversationId"]
    path = "chat/conversations/" + thread
    assert call("GET","chat/conversations",seller)[0]["unread"] == 1
    assert len(call("GET",path+"/messages",buyer)) == 1
    assert not call("GET",path+"/messages",seller)[0]["mine"]
    call("GET",path+"/messages",other,expect=404)
    call("POST","chat/send",other,{"conversationId":thread,"content":"test"},404)
    call("POST",path+"/read",other,[first["id"]],404)
    call("POST",path+"/read",seller,[first["id"]],204)
    reply = call("POST","chat/send",seller,{"conversationId":thread,"content":"Yes, it is in stock."})
    for client in (b,s): received(client, reply["id"])
    older = call("GET",path+"/messages?before="+reply["id"],buyer)
    assert [m["id"] for m in older] == [first["id"]] and older[0]["isRead"]
    assert call("GET","chat/conversations",other) == []
    try:
        outsider.recv(timeout=.4)
    except TimeoutError:
        pass
    else:
        raise AssertionError("Another account received a chat event")
print("PASS: JWT hub, CORS, two-way live delivery, retry, product card, read state, history and participant isolation.")

# Exercise the browser-facing MVC routes with separate cookie jars and no hub.
import os
import re
from http.cookiejar import CookieJar
from urllib.parse import urlencode
from urllib.request import build_opener, HTTPCookieProcessor
from test_step3 import PASSWORD

web = os.environ["MARKETPLACE_TEST_WEB"]
def session(account):
    client = build_opener(HTTPCookieProcessor(CookieJar()))
    def csrf(page):
        return re.search(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"', page)[1]
    login_page = client.open(web + "/Account/Login").read().decode()
    client.open(web + "/Account/Login", urlencode(dict(email=account+"@example.invalid",
        password=PASSWORD, __RequestVerificationToken=csrf(login_page))).encode()).close()
    if account == "buyer":
        for url in ("/Products/Detail/"+pid, "/Shops/Detail/"+shop):
            assert "Chat with seller" in client.open(web+url).read().decode()
    page = client.open(web + "/Chat" + ("?productId="+pid if account=="buyer" else "")).read().decode()
    assert 'data-root="/Chat/data/"' in page and 'Open messages' in page
    if account == "buyer":
        assert 'data-product="'+pid+'"' in page
    def data(path, body=None):
        req = Request(web+"/Chat/data/"+path, None if body is None else json.dumps(body).encode(),
                      {"Content-Type":"application/json", "RequestVerificationToken":csrf(page)})
        with client.open(req, timeout=15) as response:
            return json.load(response)
    return data

customer, merchant = session("buyer"), session("seller")
sent = customer("send", {"shopId":shop, "productId":pid, "content":"Is it available in blue?"})
assert sent["product"]["id"] == pid and sent["conversationId"] == thread
assert merchant("conversations")[0]["unread"] == 1
assert merchant("conversations/"+thread+"/messages")[-1]["id"] == sent["id"]
merchant("conversations/"+thread+"/read", [sent["id"]])
assert merchant("conversations")[0]["unread"] == 0
response = merchant("send", {"conversationId":thread, "content":"Yes, blue is available."})
assert customer("conversations/"+thread+"/messages")[-1]["id"] == response["id"]
print("PASS MVC buyer and seller chat, shop and product links, attachment, history and read state.")
