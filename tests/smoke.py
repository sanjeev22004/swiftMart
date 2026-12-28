"""Exercise a local Compose demo. Creates one synthetic customer and one unpaid order."""
import html
import http.cookiejar
import json
import re
import secrets
import urllib.parse
import urllib.request

BASE = "http://127.0.0.1:10000"
client = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))


def request(path, data=None):
    body = urllib.parse.urlencode(data).encode() if data is not None else None
    with client.open(BASE + path, data=body, timeout=60) as response:
        assert response.status == 200
        print("GET" if data is None else "POST", path, "->", response.geturl(), flush=True)
        return response.read().decode()


def post(path, form, **fields):
    token = re.search(r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"', form)
    assert token, "Form is missing its anti-forgery token"
    return request(path, dict(fields, __RequestVerificationToken=html.unescape(token[1])))


def main():
    assert "ready" in request("/healthz")
    catalog = request("/")
    assert catalog.count('class="product-item"') >= 11 and "Mango Lassi" in catalog
    for path in re.findall('<img src="(/[^"]+)"', catalog):
        with client.open(BASE + path, timeout=10) as image:
            assert image.headers.get_content_maintype() == "image" and image.read(1)
    results = request("/?searchPattern=headphones")
    assert re.search("<h3>(.*?)</h3>", results)[1] == "Noise-Canceling Headphones"
    assert "Mango Lassi" in results
    assert "Samosa" in request("/Home/ProductDetails?productId=1")

    email = "local-" + secrets.token_hex(5) + "@example.com"
    password = "Local!9" + secrets.token_hex(10)
    login = post("/Auth/Register", request("/Auth/Register"), Email=email, Name="Demo Shopper",
                 PhoneNumber="5550101234", Password=password)
    assert "Welcome back" in login
    page = post("/Auth/Login", login, UserName=email, Password=password)
    assert email in page and "Log out" in page
    for product, quantity in [(1, 2), (2, 1)]:
        page = post(f"/Home/ProductDetails?productId={product}", page, ProductId=product, Count=quantity)
        assert "View cart" in page
    cart = request("/Cart/CartIndex")
    assert "Samosa" in cart and "Paneer Butter Masala" in cart and "$43.99" in cart
    remove = re.search(r'action="(/Cart/Remove[^"]+)"[^>]*>\s*<button [^>]*aria-label="Remove Paneer', cart)
    assert remove
    cart = post(html.unescape(remove[1]), cart)
    assert "Paneer" not in cart and "$30.00" in cart
    review = request("/Cart/Checkout")
    if "Place demo order" not in review:
        raise RuntimeError("Refusing to submit a non-demo checkout")
    receipt = post("/Cart/Checkout", review)
    assert "Demo order saved" in receipt and "Samosa" in receipt and "$30.00" in receipt
    assert "Your cart is empty" in request("/Cart/CartIndex")
    assert "Log in" in request("/Auth/Logout")
    assert "Log out" in post("/Auth/Login", request("/Auth/Login"), UserName=email, Password=password)
    orders = json.loads(request("/Order/GetAll?status=all"))["data"]
    assert len(orders) == 1 and orders[0]["orderTotal"] == 30 and orders[0]["status"] == "Demo"
    assert "Samosa" in request("/Order/OrderDetail?orderId=" + str(orders[0]["orderHeaderId"]))
    print("Demo checkout and order history passed.")


if __name__ == "__main__":
    main()
