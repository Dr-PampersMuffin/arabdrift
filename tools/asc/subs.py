"""Create the monthly pearl card subscription in App Store Connect (idempotent): the subscription group "Pearl Card",
the one-month auto-renewing subscription with English and Arabic names, the US price of $4.99 with Apple's equalized
price in every other territory, availability everywhere, and the review screenshot.

Runs in CI (.github/workflows/iap.yml, branch run/subs-*) with the App Store Connect API key from repository secrets.
Prints a short report; never prints the key.
"""
import json, os, sys, time

import jwt
import requests

BUNDLE = "world.embur.arabdrift"
API = "https://api.appstoreconnect.apple.com"
PID = BUNDLE + ".pearl_card_monthly"
USD = "4.99"
SHOT = "art/asc/iap_review.png"
GROUP = ("Pearl Card", "Pearl Card", "بطاقة اللؤلؤ")   # reference name, en, ar
LOC = (("en-US", "Monthly Pearl Card", "300 pearls now, 60 every day, +25% cash."),
       ("ar-SA", "بطاقة اللؤلؤ الشهرية", "٣٠٠ لؤلؤة فوراً و٦٠ كل يوم وكاش أكثر بالربع."))
REVIEW_NOTE = ("Monthly auto-renewing subscription. On purchase the player gets 300 pearls; while active, 60 pearls can be "
               "collected once a day on the offers page (Garage > التعديل > + > العروض) and cash earned by playing is +25%. "
               "Price, length and renewal terms are shown on the buy screen with links to the Terms, Privacy and "
               "Manage Subscription.")


def token():
    key = os.environ["APPSTORE_P8"].replace("\\n", "\n")
    now = int(time.time())
    return jwt.encode({"iss": os.environ["APPSTORE_ISSUER_ID"].strip(), "iat": now, "exp": now + 1100, "aud": "appstoreconnect-v1"},
                      key, algorithm="ES256", headers={"kid": os.environ["APPSTORE_KEY_ID"].strip(), "typ": "JWT"})


H = {"Authorization": "Bearer " + token(), "Content-Type": "application/json"}


def call(method, path, body=None, quiet=False):
    r = requests.request(method, path if path.startswith("http") else API + path, headers=H, data=json.dumps(body) if body is not None else None, timeout=60)
    if r.status_code >= 300:
        if not quiet:
            print(f"{method} {path.split('?')[0]} -> {r.status_code}: {r.text[:500]}")
        return None
    return r.json() if r.text else {}


def pages(path):
    out, url = [], path
    while url:
        res = call("GET", url)
        if not res:
            break
        out += res.get("data", [])
        url = (res.get("links") or {}).get("next")
    return out


app = call("GET", f"/v1/apps?filter[bundleId]={BUNDLE}")
if not app or not app["data"]:
    sys.exit("app not found")
app_id = app["data"][0]["id"]
print("app", app_id)

# ---- group
groups = pages(f"/v1/apps/{app_id}/subscriptionGroups?limit=50")
gid = next((g["id"] for g in groups if g["attributes"]["referenceName"] == GROUP[0]), None)
if gid is None:
    res = call("POST", "/v1/subscriptionGroups", {"data": {"type": "subscriptionGroups", "attributes": {"referenceName": GROUP[0]},
                                                           "relationships": {"app": {"data": {"type": "apps", "id": app_id}}}}})
    if not res:
        sys.exit("could not create the group")
    gid = res["data"]["id"]
    print("group created")
else:
    print("group exists")
have = {l["attributes"]["locale"] for l in pages(f"/v1/subscriptionGroups/{gid}/subscriptionGroupLocalizations?limit=50")}
for loc, name in (("en-US", GROUP[1]), ("ar-SA", GROUP[2])):
    if loc not in have:
        ok = call("POST", "/v1/subscriptionGroupLocalizations", {"data": {"type": "subscriptionGroupLocalizations", "attributes": {"locale": loc, "name": name},
                                                                          "relationships": {"subscriptionGroup": {"data": {"type": "subscriptionGroups", "id": gid}}}}})
        print("  group name", loc, "ok" if ok else "FAILED")

# ---- subscription
subs = pages(f"/v1/subscriptionGroups/{gid}/subscriptions?limit=50")
sid = next((s["id"] for s in subs if s["attributes"]["productId"] == PID), None)
if sid is None:
    res = call("POST", "/v1/subscriptions", {"data": {"type": "subscriptions",
        "attributes": {"name": "Pearl Card Monthly", "productId": PID, "subscriptionPeriod": "ONE_MONTH", "groupLevel": 1,
                       "familySharable": False, "reviewNote": REVIEW_NOTE},
        "relationships": {"group": {"data": {"type": "subscriptionGroups", "id": gid}}}}})
    if not res:
        sys.exit("could not create the subscription")
    sid = res["data"]["id"]
    print("subscription created")
else:
    print("subscription exists")
have = {l["attributes"]["locale"] for l in pages(f"/v1/subscriptions/{sid}/subscriptionLocalizations?limit=50")}
for loc, name, desc in LOC:
    if loc not in have:
        ok = call("POST", "/v1/subscriptionLocalizations", {"data": {"type": "subscriptionLocalizations", "attributes": {"locale": loc, "name": name, "description": desc},
                                                                     "relationships": {"subscription": {"data": {"type": "subscriptions", "id": sid}}}}})
        print("  name", loc, "ok" if ok else "FAILED")

# ---- availability (all territories, and new ones)
terr = pages("/v1/territories?limit=200")
if not call("GET", f"/v1/subscriptions/{sid}/subscriptionAvailability", quiet=True):
    ok = call("POST", "/v1/subscriptionAvailabilities", {"data": {"type": "subscriptionAvailabilities", "attributes": {"availableInNewTerritories": True},
        "relationships": {"subscription": {"data": {"type": "subscriptions", "id": sid}},
                          "availableTerritories": {"data": [{"type": "territories", "id": t["id"]} for t in terr]}}}})
    print("availability", "ok" if ok else "FAILED")
else:
    print("availability set")

# ---- prices: the US price point, then Apple's equalized price in every other territory
priced = {p["relationships"]["territory"]["data"]["id"] for p in pages(f"/v1/subscriptions/{sid}/prices?include=territory&limit=200")
          if p.get("relationships", {}).get("territory", {}).get("data")}
usa = next((p for p in pages(f"/v1/subscriptions/{sid}/pricePoints?filter[territory]=USA&limit=200") if p["attributes"]["customerPrice"] == USD), None)
if usa is None:
    print("US price point not found for", USD)
else:
    points = [("USA", usa["id"])] + [(e["relationships"]["territory"]["data"]["id"], e["id"])
                                     for e in pages(f"/v1/subscriptionPricePoints/{usa['id']}/equalizations?include=territory&limit=200")
                                     if e.get("relationships", {}).get("territory", {}).get("data")]
    made = failed = 0
    for tid, ppid in points:
        if tid in priced:
            continue
        ok = call("POST", "/v1/subscriptionPrices", {"data": {"type": "subscriptionPrices", "attributes": {"preserveCurrentPrice": False},
            "relationships": {"subscription": {"data": {"type": "subscriptions", "id": sid}},
                              "subscriptionPricePoint": {"data": {"type": "subscriptionPricePoints", "id": ppid}},
                              "territory": {"data": {"type": "territories", "id": tid}}}}}, quiet=True)
        made += 1 if ok else 0
        failed += 0 if ok else 1
    print(f"prices: {len(priced)} already, {made} added, {failed} failed")

# ---- review screenshot
if os.path.exists(SHOT) and not call("GET", f"/v1/subscriptions/{sid}/appStoreReviewScreenshot", quiet=True):
    data = open(SHOT, "rb").read()
    res = call("POST", "/v1/subscriptionAppStoreReviewScreenshots", {"data": {"type": "subscriptionAppStoreReviewScreenshots",
        "attributes": {"fileName": os.path.basename(SHOT), "fileSize": len(data)},
        "relationships": {"subscription": {"data": {"type": "subscriptions", "id": sid}}}}})
    if res:
        for op in res["data"]["attributes"].get("uploadOperations", []):
            hdr = {h["name"]: h["value"] for h in op.get("requestHeaders", [])}
            requests.request(op["method"], op["url"], headers=hdr, data=data[op["offset"]:op["offset"] + op["length"]], timeout=60)
        import hashlib
        done = call("PATCH", f"/v1/subscriptionAppStoreReviewScreenshots/{res['data']['id']}", {"data": {"type": "subscriptionAppStoreReviewScreenshots",
            "id": res["data"]["id"], "attributes": {"uploaded": True, "sourceFileChecksum": hashlib.md5(data).hexdigest()}}})
        print("review screenshot", "ok" if done else "FAILED")
else:
    print("review screenshot set or missing file")
print("state:", (call("GET", f"/v1/subscriptions/{sid}") or {}).get("data", {}).get("attributes", {}).get("state"))
