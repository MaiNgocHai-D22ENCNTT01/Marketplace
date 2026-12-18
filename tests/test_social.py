"""Check configured OAuth redirects locally without sending credentials to providers."""
import os
import re
from http.cookiejar import CookieJar
from urllib.error import HTTPError
from urllib.parse import urlsplit, parse_qs, urlencode
from urllib.request import build_opener, HTTPRedirectHandler, HTTPCookieProcessor


class StopRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


base = os.environ["MARKETPLACE_TEST_WEB"]
for provider, host in (("Google", "accounts.google.com"), ("Facebook", "www.facebook.com")):
    cookies = HTTPCookieProcessor(CookieJar())
    client = build_opener(cookies, StopRedirect())
    page = client.open(base + "/Account/Login").read().decode()
    assert "Continue with " + provider in page
    token = re.search(r'name="__RequestVerificationToken"[^>]+value="([^"]+)"', page)[1]
    body = urlencode(dict(provider=provider, returnUrl="/Orders", __RequestVerificationToken=token)).encode()
    try:
        client.open(base + "/Account/Social", body)
        raise AssertionError("Expected an OAuth redirect")
    except HTTPError as exc:
        assert exc.code == 302
        target = urlsplit(exc.headers["Location"])
    assert target.scheme == "https" and target.hostname == host
    query = parse_qs(target.query)
    assert "client_secret" not in query and "code_verifier" not in query
    assert query["redirect_uri"][0].endswith("/Account/SocialCallback/" + provider)
    if provider == "Google":
        assert query["code_challenge_method"] == ["S256"] and query["code_challenge"]
    callback = base + "/Account/SocialCallback/" + provider + "?error=access_denied&state=" + query["state"][0]
    browser = build_opener(cookies)
    cancelled = browser.open(callback).read().decode()
    assert "sign-in was cancelled" in cancelled and 'value="/Orders"' in cancelled
    assert "expired or is invalid" in browser.open(callback).read().decode()
    print("PASS:", provider, "redirect, cancellation and state reuse protection")
