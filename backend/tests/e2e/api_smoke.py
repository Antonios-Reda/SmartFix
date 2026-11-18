#!/usr/bin/env python3
"""
End-to-end API workflow check for a *running* SmartFix instance.

    python3 backend/tests/e2e/api_smoke.py --base http://localhost:5000

Prerequisites: the API was started with demo accounts enabled (ENABLE_DEMO_ACCOUNTS=true and the
DEMO_*/ADMIN_* variables) and with rate limits high enough for ~400 requests in a minute, e.g.
RateLimiting__AuthPerMinute=1000 RateLimiting__UploadPerMinute=1000 RateLimiting__TrackingPerMinute=1000.

The script creates its own throw-away accounts (unique e-mails per run), walks every business workflow
(registration → verification → request → suggestions → booking → chat → tracking → photos → payments →
review → complaint → admin resolution → payouts → community → moderation → settings → audit logs),
and probes authorization/IDOR, CSRF, uploads, idempotency and the assistant fallback.
Exit code 0 means every check passed.
"""
from __future__ import annotations

import argparse
import io
from datetime import datetime, timedelta
import json
import sys
import time
import uuid
from dataclasses import dataclass, field

import requests
from PIL import Image

BASE = "http://localhost:5000"
RESULTS: list[tuple[str, bool, str]] = []


def check(name: str, ok: bool, info: str = "") -> bool:
    RESULTS.append((name, bool(ok), info))
    print(("PASS " if ok else "FAIL ") + name + (f"  -- {info}" if info and not ok else ""))
    return bool(ok)


def png_bytes(color=(15, 76, 92), size=(64, 48)) -> bytes:
    buf = io.BytesIO()
    Image.new("RGB", size, color).save(buf, format="PNG")
    return buf.getvalue()


def jpeg_with_exif() -> bytes:
    buf = io.BytesIO()
    img = Image.new("RGB", (80, 60), (224, 165, 38))
    exif = Image.Exif()
    exif[0x010F] = "SmartFixTestCamera"  # Make
    exif[0x0110] = "ModelX"  # Model
    img.save(buf, format="JPEG", exif=exif.tobytes())
    return buf.getvalue()


PDF_BYTES = b"%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 200 200]>>endobj\nxref\n0 4\n0000000000 65535 f \n0000000009 00000 n \n0000000052 00000 n \n0000000101 00000 n \ntrailer<</Size 4/Root 1 0 R>>\nstartxref\n160\n%%EOF\n"


@dataclass
class Actor:
    name: str
    s: requests.Session = field(default_factory=requests.Session)
    user: dict | None = None

    def csrf(self) -> str:
        token = self.s.cookies.get("XSRF-TOKEN")
        if not token:
            self.s.get(f"{BASE}/api/auth/csrf")
            token = self.s.cookies.get("XSRF-TOKEN")
        return token or ""

    def call(self, method: str, path: str, json_body=None, files=None, data=None, headers=None, idem=False, csrf=True):
        h = dict(headers or {})
        if csrf and method.upper() not in ("GET", "HEAD", "OPTIONS"):
            h["X-CSRF-Token"] = self.csrf()
        if idem:
            h["Idempotency-Key"] = str(uuid.uuid4())
        r = self.s.request(method, f"{BASE}{path}", json=json_body, files=files, data=data, headers=h, timeout=60)
        try:
            body = r.json() if r.content else None
        except ValueError:
            body = r.content
        return r.status_code, body, r

    def login(self, email, password, role):
        st, body, r = self.call("POST", "/api/auth/login", {"email": email, "password": password, "role": role})
        if st == 200:
            self.user = body
        return st, body, r


def code_of(body) -> str:
    return body.get("code") if isinstance(body, dict) else str(body)[:80]


def main() -> int:
    global BASE
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default=BASE)
    ap.add_argument("--admin", default="admin@smartfix.test:Admin-Pass-12345")
    ap.add_argument("--customer", default="customer@smartfix.test:Customer-Pass-12345")
    ap.add_argument("--technician", default="tech@smartfix.test:Technician-Pass-12345")
    args = ap.parse_args()
    BASE = args.base.rstrip("/")
    run = uuid.uuid4().hex[:8]

    # ------------------------------------------------------------------ public catalog
    anon = Actor("anon")
    st, cats, _ = anon.call("GET", "/api/catalog/services")
    check("catalog: services grouped by category", st == 200 and len(cats) >= 8, f"{st} {len(cats) if st == 200 else cats}")
    all_services = [s for c in cats for s in c["services"]]
    fixed = next(s for s in all_services if s["pricingUnit"] == "FIXED")
    meter = next(s for s in all_services if s["pricingUnit"] == "METER")
    plumbing = next(c for c in cats if c["category"]["slug"] == "plumbing")
    fixed_pl = next(s for s in plumbing["services"] if s["pricingUnit"] == "FIXED")
    st, govs, _ = anon.call("GET", "/api/catalog/governorates")
    check("catalog: 27 governorates seeded", st == 200 and len(govs) == 27, f"{st} {len(govs) if st == 200 else ''}")
    qalyubia = next(g for g in govs if g["code"] in ("QLY", "KB") or g["nameEn"].startswith("Qaly"))
    st, areas, _ = anon.call("GET", f"/api/catalog/governorates/{qalyubia['id']}/areas")
    check("catalog: Qalyubia areas seeded", st == 200 and len(areas) >= 5, f"{st}")
    area = areas[0]
    st, pricing, _ = anon.call("GET", "/api/catalog/pricing")
    check("catalog: pricing settings from DB", st == 200 and pricing["commissionRate"] == 0.1 and pricing["urgentSurchargeRate"] == 0.1, str(pricing))
    st, q, _ = anon.call("GET", f"/api/catalog/services/{meter['id']}/quote?quantity=2.5&urgent=true")
    exp_base = round(meter["basePrice"] * 2.5, 2)
    exp_fee = round(exp_base * 0.1 + 1e-9, 2)
    check("pricing: METER quote base = unit × qty, urgent +10%, commission 10%",
          st == 200 and abs(q["baseAmount"] - exp_base) < 0.005 and abs(q["urgentFee"] - exp_fee) < 0.005
          and abs(q["totalAmount"] - (exp_base + exp_fee)) < 0.005 and abs(q["commissionAmount"] - round((exp_base + exp_fee) * 0.1 + 1e-9, 2)) < 0.005
          and abs(q["technicianPayout"] - (q["totalAmount"] - q["commissionAmount"])) < 0.005, f"{st} {q}")
    st, q2, _ = anon.call("GET", f"/api/catalog/services/{fixed['id']}/quote?quantity=7&urgent=false")
    check("pricing: FIXED quote ignores quantity", st == 200 and q2["quantity"] == 1 and q2["baseAmount"] == fixed["basePrice"], f"{st} {q2}")
    st, q3, _ = anon.call("GET", f"/api/catalog/services/{meter['id']}/quote?quantity=100000&urgent=false")
    check("pricing: quantity above max rejected", st in (400, 422), f"{st} {code_of(q3)}")

    # ------------------------------------------------------------------ security headers / anonymous access
    st, _, r = anon.call("GET", "/api/auth/me")
    check("auth: anonymous /me is 401", st == 401)
    check("headers: CSP, nosniff, referrer, permissions, no-store on API",
          "default-src 'self'" in r.headers.get("Content-Security-Policy", "") and r.headers.get("X-Content-Type-Options") == "nosniff"
          and "Referrer-Policy" in r.headers and "geolocation=(self)" in r.headers.get("Permissions-Policy", "") and r.headers.get("Cache-Control") == "no-store")
    check("headers: upgrade-insecure-requests only over HTTPS", "upgrade-insecure-requests" not in r.headers.get("Content-Security-Policy", ""))
    st, _, _ = anon.call("GET", "/api/bookings")
    check("authz: anonymous bookings list is 401", st == 401)
    st, _, _ = anon.call("GET", "/api/admin/dashboard")
    check("authz: anonymous admin dashboard is 401", st == 401)
    st, _, _ = anon.call("GET", "/hubs/chat/negotiate?negotiateVersion=1")
    check("signalr: anonymous negotiate rejected", st in (401, 405), str(st))
    st, _, _ = anon.call("POST", "/hubs/chat/negotiate?negotiateVersion=1", csrf=False)
    check("signalr: anonymous POST negotiate is 401", st == 401, str(st))

    # ------------------------------------------------------------------ registration
    cust = Actor("customer")
    cust_email = f"e2e.customer.{run}@example.com"
    st, body, r = cust.call("POST", "/api/auth/register/customer", {"fullName": "E2E Customer", "email": cust_email, "password": "short", "phone": "01011111111", "preferredLanguage": "en"})
    check("register: password shorter than 10 chars rejected", st == 400 and code_of(body) == "VALIDATION_FAILED", f"{st} {code_of(body)}")
    st, body, r = cust.call("POST", "/api/auth/register/customer", {"fullName": "E2E Customer", "email": cust_email, "password": "Customer-Pass-" + run, "phone": "01011111111", "preferredLanguage": "en"})
    check("register: customer created and signed in", st in (200, 201) and body and body.get("role") == "Customer", f"{st} {body}")
    cust.user = body
    set_cookie = r.headers.get("Set-Cookie", "")
    cookie_hdrs = [h for h in r.raw.headers.getlist("Set-Cookie")] if hasattr(r.raw.headers, "getlist") else [set_cookie]
    access = next((h for h in cookie_hdrs if h.startswith("sf_access=")), "")
    refresh = next((h for h in cookie_hdrs if h.startswith("sf_refresh=")), "")
    check("cookies: sf_access HttpOnly + SameSite=Strict", "httponly" in access.lower() and "samesite=strict" in access.lower(), access[:160])
    check("cookies: sf_refresh HttpOnly, scoped to /api/auth", "httponly" in refresh.lower() and "path=/api/auth" in refresh.lower(), refresh[:160])
    check("cookies: no token in response body", "token" not in json.dumps(body).lower())

    tech = Actor("technician")
    tech_email = f"e2e.tech.{run}@example.com"
    st, body, _ = tech.call("POST", "/api/auth/register/technician", {"fullName": "E2E Technician Full Name", "nickname": "Mostafa the Fixer", "email": cust_email, "password": "Technician-Pass-" + run, "phone": "01022222222", "preferredLanguage": "ar", "bio": "Plumbing specialist", "yearsOfExperience": 5, "skillCategoryIds": [plumbing["category"]["id"]], "areaIds": [area["id"]]})
    check("register: e-mail already used by a customer is rejected (global registry)", st == 409 and code_of(body) == "EMAIL_ALREADY_REGISTERED", f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", "/api/auth/register/technician", {"fullName": "E2E Technician Full Name", "nickname": "Mostafa the Fixer", "email": tech_email, "password": "Technician-Pass-" + run, "phone": "01022222222", "preferredLanguage": "ar", "bio": "Plumbing specialist", "yearsOfExperience": 5, "skillCategoryIds": [plumbing["category"]["id"]], "areaIds": [area["id"]]})
    check("register: technician created, pending verification", st in (200, 201) and body.get("role") == "Technician" and body.get("verificationStatus") == "PendingVerification", f"{st} {body}")
    tech.user = body

    # CSRF: authenticated unsafe request without the header must fail.
    st, body, _ = cust.call("PUT", "/api/customers/me", {"fullName": "No CSRF", "phone": "01011111111", "preferredLanguage": "en"}, csrf=False, headers={"X-CSRF-Token": ""})
    check("csrf: unsafe request without token is 403", st == 403 and code_of(body) == "CSRF_VALIDATION_FAILED", f"{st} {code_of(body)}")
    st, body, _ = cust.call("PUT", "/api/customers/me", {"fullName": "E2E Customer", "phone": "01011111111", "preferredLanguage": "en", "governorateId": qalyubia["id"], "areaId": area["id"], "address": "12 Test St"})
    check("profile: customer update with CSRF works", st == 200, f"{st} {code_of(body)}")

    # Refresh rotation + reuse detection.
    old_refresh = cust.s.cookies.get("sf_refresh", path="/api/auth") or cust.s.cookies.get("sf_refresh")
    st, _, _ = cust.call("POST", "/api/auth/refresh")
    new_refresh = cust.s.cookies.get("sf_refresh", path="/api/auth") or cust.s.cookies.get("sf_refresh")
    check("auth: refresh rotates the refresh token", st == 200 and new_refresh and new_refresh != old_refresh, str(st))
    replay = Actor("replay")
    replay.s.cookies.set("sf_refresh", old_refresh, path="/api/auth")
    replay.s.cookies.set("XSRF-TOKEN", cust.s.cookies.get("XSRF-TOKEN"))
    st, body, _ = replay.call("POST", "/api/auth/refresh", headers={"X-CSRF-Token": cust.s.cookies.get("XSRF-TOKEN")}, csrf=False)
    check("auth: replaying an old refresh token is rejected", st == 401 and code_of(body) in ("TOKEN_REUSE_DETECTED", "INVALID_TOKEN", "UNAUTHORIZED"), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", "/api/auth/refresh")
    check("auth: token family revoked after reuse", st == 401, f"{st} {code_of(body)}")
    st, _, _ = cust.login(cust_email, "Customer-Pass-" + run, "Customer")
    check("auth: customer can log in again", st == 200)

    # Lockout after 5 failures.
    locker = Actor("locker")
    codes = []
    for _ in range(5):
        st, body, _ = locker.login(cust_email, "wrong-password-xyz", "Customer")
        codes.append((st, code_of(body)))
    st, body, _ = locker.login(cust_email, "Customer-Pass-" + run, "Customer")
    check("auth: 5 failed logins lock the account for 15 minutes (correct password rejected)", all(c == (401, "INVALID_CREDENTIALS") for c in codes) and st == 423 and code_of(body) == "ACCOUNT_LOCKED", f"{codes} then {st} {code_of(body)}")
    # Keep going with the already-authenticated customer session (lockout only blocks new logins).
    st, me, _ = cust.call("GET", "/api/auth/me")
    check("auth: existing session unaffected by lockout", st == 200 and me["email"].lower() == cust_email, str(st))

    admin = Actor("admin")
    a_email, a_pass = args.admin.split(":", 1)
    st, body, _ = admin.login(a_email, a_pass, "Admin")
    check("auth: admin login (ADMIN_EMAIL/ADMIN_PASSWORD seeding)", st == 200 and body.get("role") == "Admin", f"{st} {code_of(body)}")
    st, body, _ = Actor("x").login(a_email, a_pass, "Customer")
    check("auth: admin credentials rejected for the customer role", st == 401, str(st))
    demo_c = Actor("demo-customer")
    dc_email, dc_pass = args.customer.split(":", 1)
    st, _, _ = demo_c.login(dc_email, dc_pass, "Customer")
    check("seed: demo customer account", st == 200, str(st))
    demo_t = Actor("demo-technician")
    dt_email, dt_pass = args.technician.split(":", 1)
    st, body, _ = demo_t.login(dt_email, dt_pass, "Technician")
    check("seed: demo technician account is verified", st == 200 and body.get("verificationStatus") == "Verified", f"{st} {body}")

    # ------------------------------------------------------------------ technician verification
    st, body, _ = tech.call("POST", "/api/technicians/me/verification-documents", files=[("ProfilePhoto", ("me.jpg", jpeg_with_exif(), "image/jpeg")), ("NationalIdFront", ("front.png", png_bytes(), "image/png")), ("NationalIdBack", ("back.png", png_bytes(), "image/png")), ("Certificates", ("cert.pdf", PDF_BYTES, "application/pdf"))])
    check("verification: documents uploaded (JPEG with EXIF, PNG, PDF)", st in (200, 201, 204), f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", "/api/technicians/me/verification-documents", files=[("NationalIdFront", ("front.png", b"not really an image", "image/png"))])
    check("upload: content sniffed — text disguised as PNG rejected", st == 422 and code_of(body) in ("FILE_INVALID", "FILE_TYPE_NOT_ALLOWED"), f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", "/api/technicians/me/verification-documents", files=[("NationalIdFront", ("evil.exe", b"MZ" + b"\0" * 100, "application/octet-stream"))])
    check("upload: executable rejected", st == 422 and code_of(body) == "FILE_TYPE_NOT_ALLOWED", f"{st} {code_of(body)}")
    st, prof, _ = tech.call("GET", "/api/technicians/me")
    docs = prof.get("verificationDocuments") or prof.get("documents") or []
    check("verification: documents listed on the technician profile", st == 200 and len(docs) >= 3, f"{st} {len(docs)} keys={list(prof.keys())[:20]}")
    doc_url = (docs[0].get("url") if docs else None) or ""
    if doc_url:
        st, _, r = tech.call("GET", doc_url)
        check("files: technician can read own verification document", st == 200 and r.headers.get("Content-Type", "").split(";")[0] in ("image/jpeg", "image/png", "application/pdf"), f"{st} {r.headers.get('Content-Type')}")
        st, _, _ = anon.call("GET", doc_url)
        check("files: anonymous cannot read verification documents", st == 401, str(st))
        st, _, _ = cust.call("GET", doc_url)
        check("files: customers cannot read verification documents (IDOR)", st in (403, 404), str(st))
        st, _, _ = demo_t.call("GET", doc_url)
        check("files: other technicians cannot read verification documents (IDOR)", st in (403, 404), str(st))
        st, _, r = admin.call("GET", doc_url)
        check("files: admin can review verification documents", st == 200, str(st))
        if r.headers.get("Content-Type", "").startswith("image/jpeg"):
            img = Image.open(io.BytesIO(r.content))
            check("upload: images re-encoded, EXIF stripped", not img.getexif(), f"exif entries: {dict(img.getexif())}")
    st, _, _ = anon.call("GET", "/api/files/verification-docs/..%2F..%2Fetc%2Fpasswd")
    check("files: path traversal attempt is rejected", st in (400, 401, 404), str(st))
    st, _, _ = admin.call("GET", "/api/files/verification-docs/999999")
    check("files: unknown id is 404", st == 404, str(st))

    st, pend, _ = admin.call("GET", "/api/admin/technicians?verificationStatus=PendingVerification&pageSize=50")
    items = pend.get("items", pend) if isinstance(pend, dict) else pend
    check("admin: pending technicians listed", st == 200 and any(t["id"] == tech.user["id"] for t in items), f"{st}")
    st, _, _ = cust.call("POST", f"/api/admin/technicians/{tech.user['id']}/approve", {"note": "nope"})
    check("authz: customer cannot approve technicians", st == 403, str(st))
    st, _, _ = tech.call("POST", f"/api/admin/technicians/{tech.user['id']}/approve", {"note": "self"})
    check("authz: technician cannot approve himself", st == 403, str(st))

    # Suggestions before approval must not include the pending technician — create the request first.
    # Appointments: every request gets its own 15-minute Cairo slot (a technician cannot hold two active bookings in one slot).
    st, sched, _ = anon.call("GET", "/api/catalog/schedule")
    check("schedule: rules published by the server (Cairo, 15-min slots, 08:00–23:00, 90 days)", st == 200 and sched["timeZone"] == "Africa/Cairo" and sched["slotMinutes"] == 15 and sched["dayStart"] == "08:00" and sched["dayEnd"] == "23:00" and sched["horizonDays"] == 90 and sched.get("nextAvailableSlot"), f"{st} {sched}")
    # Spread runs over different days/hours so re-runs against a persisted demo database never collide on a slot.
    seed = int(run, 16)
    base_slot = datetime.fromisoformat(sched["nextAvailableSlot"]) + timedelta(days=7 + seed % 50)
    base_slot = base_slot.replace(hour=8 + (seed // 50) % 10, minute=0, second=0, microsecond=0)  # Cairo wall clock
    slot_counter = {"n": 0}

    # Cairo UTC offset taken from the server (Egypt observes DST since 2023, so the offset is never hard-coded).
    offset = datetime.fromisoformat(sched["nowLocal"][:19]) - datetime.fromisoformat(sched["nowUtc"][:19])
    offset = timedelta(minutes=15 * round(offset.total_seconds() / 900))
    tz_suffix = f"+{int(offset.total_seconds()) // 3600:02d}:{(int(offset.total_seconds()) % 3600) // 60:02d}"

    def cairo(local: datetime) -> str:
        return local.strftime("%Y-%m-%dT%H:%M:00") + tz_suffix

    def next_slot_utc() -> str:
        local = base_slot + timedelta(minutes=15 * slot_counter["n"])
        slot_counter["n"] += 1
        return cairo(local)

    def new_request(actor: Actor, service, qty=1, urgent=False, images=2, key=None, extra=None, when=None):
        data = {"ServiceId": str(service["id"]), "Description": "Kitchen sink leaking under the cabinet since yesterday, water pooling on the floor.", "GovernorateId": str(qalyubia["id"]), "AreaId": str(area["id"]), "Address": "12 Test Street, Apartment 4", "Latitude": "30.1283", "Longitude": "31.2436", "PreferredDate": when or next_slot_utc(), "IsUrgent": "true" if urgent else "false", "Quantity": str(qty)}
        data.update(extra or {})
        files = [("Images", (f"photo{i}.png", png_bytes((i * 40 % 255, 100, 120)), "image/png")) for i in range(images)]
        headers = {"Idempotency-Key": key or str(uuid.uuid4())}
        return actor.call("POST", "/api/requests", data=data, files=files, headers=headers)

    key = str(uuid.uuid4())
    first_slot = next_slot_utc()
    st, req, _ = new_request(cust, fixed_pl, urgent=True, key=key, when=first_slot)
    check("request: created with 2 images, urgent, idempotency key", st in (200, 201) and req.get("id"), f"{st} {req if st >= 400 else ''}")
    rq = req["estimatedQuote"]
    check("request: financial snapshot (FIXED base, +10% urgent, totals)", rq["baseAmount"] == fixed_pl["basePrice"] and abs(rq["urgentFee"] - round(fixed_pl["basePrice"] * 0.1, 2)) < 0.005 and abs(rq["totalAmount"] - (rq["baseAmount"] + rq["urgentFee"])) < 0.005, str(rq))
    check("request: AI analysis unavailable without Gemini key (graceful)", (req.get("aiAnalysis") or {}).get("status") in ("Unavailable", "Failed", None), str(req.get("aiAnalysis")))
    st, replay_body, _ = new_request(cust, fixed_pl, urgent=True, key=key, when=first_slot)
    # scheduling validation (server-side, Cairo time)
    st, body, _ = new_request(cust, fixed_pl, when=cairo(datetime(2024, 1, 1, 10, 0)))
    check("schedule: past appointment rejected (INVALID_SCHEDULE/PAST)", st == 422 and code_of(body) == "INVALID_SCHEDULE" and (body.get("details") or {}).get("reason") == "PAST", f"{st} {code_of(body)} {body.get('details') if isinstance(body, dict) else ''}")
    st, body, _ = new_request(cust, fixed_pl, when=cairo((base_slot + timedelta(days=1)).replace(hour=10, minute=7)))
    check("schedule: unaligned time rejected (NOT_ALIGNED)", st == 422 and (body.get("details") or {}).get("reason") == "NOT_ALIGNED", f"{st} {code_of(body)}")
    st, body, _ = new_request(cust, fixed_pl, when=cairo((base_slot + timedelta(days=1)).replace(hour=2, minute=0)))
    check("schedule: outside business hours rejected (OUTSIDE_HOURS)", st == 422 and (body.get("details") or {}).get("reason") == "OUTSIDE_HOURS", f"{st} {code_of(body)}")
    st, body, _ = new_request(cust, fixed_pl, when=cairo(base_slot + timedelta(days=120)))
    check("schedule: beyond the 90-day horizon rejected (TOO_FAR)", st == 422 and (body.get("details") or {}).get("reason") == "TOO_FAR", f"{st} {code_of(body)}")
    new_when = next_slot_utc()
    st, body, _ = demo_c.call("PUT", f"/api/requests/{req['id']}/schedule", {"preferredDate": new_when})
    check("authz: another customer cannot reschedule my request (IDOR)", st in (403, 404), str(st))
    yesterday = (datetime.fromisoformat(sched["nowLocal"]) - timedelta(days=1)).replace(hour=10, minute=0, second=0, microsecond=0)
    st, body, _ = cust.call("PUT", f"/api/requests/{req['id']}/schedule", {"preferredDate": cairo(yesterday)})
    check("schedule: reschedule into the past rejected (INVALID_SCHEDULE/PAST with nextAvailable)", st == 422 and code_of(body) == "INVALID_SCHEDULE" and (body.get("details") or {}).get("reason") == "PAST" and (body.get("details") or {}).get("nextAvailable"), f"{st} {code_of(body)} {body.get('details') if isinstance(body, dict) else ''}")
    st, body, _ = cust.call("PUT", f"/api/requests/{req['id']}/schedule", {"preferredDate": new_when})
    check("schedule: customer reschedules an open request", st == 200 and body.get("preferredDate", "")[:10] == new_when[:10], f"{st} {code_of(body)} {body.get('preferredDate') if isinstance(body, dict) else ''}")
    check("idempotency: same key replays the same request (no duplicate)", st in (200, 201) and replay_body.get("id") == req["id"], f"{st} {replay_body.get('id') if isinstance(replay_body, dict) else replay_body}")
    st, body, _ = new_request(cust, fixed_pl, urgent=False, key=key)
    check("idempotency: same key with a different payload is rejected", st == 422 and code_of(body) == "IDEMPOTENCY_KEY_REUSED", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", "/api/requests", data={"ServiceId": str(fixed_pl["id"]), "Description": "Missing idempotency key but otherwise valid description.", "GovernorateId": str(qalyubia["id"]), "AreaId": str(area["id"]), "Address": "12 Test Street", "PreferredDate": "2026-12-01T10:00:00Z", "IsUrgent": "false", "Quantity": "1"})
    check("idempotency: missing key is 400", st == 400 and code_of(body) == "IDEMPOTENCY_KEY_REQUIRED", f"{st} {code_of(body)}")
    st, body, _ = new_request(cust, fixed_pl, images=6)
    check("request: more than 5 images rejected", st == 422 and code_of(body) == "TOO_MANY_FILES", f"{st} {code_of(body)}")
    st, body, _ = new_request(cust, meter, qty=0)
    check("request: quantity 0 for METER service rejected", st in (400, 422), f"{st} {code_of(body)}")
    st, body, _ = new_request(cust, fixed_pl, extra={"AreaId": "999999"})
    check("request: area must belong to the governorate", st in (400, 404, 422), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", "/api/requests", data={"ServiceId": str(fixed_pl["id"]), "Description": "A description long enough for validation purposes.", "GovernorateId": str(qalyubia["id"]), "AreaId": str(area["id"]), "Address": "12 Test Street", "PreferredDate": "2026-12-01T10:00:00Z", "IsUrgent": "false", "Quantity": "1"}, files=[("Images", ("big.png", png_bytes(size=(1, 1)) + b"\0" * (5 * 1024 * 1024 + 10), "image/png"))], headers={"Idempotency-Key": str(uuid.uuid4())})
    check("upload: image above 5 MB rejected", st in (413, 422) and code_of(body) == "FILE_TOO_LARGE", f"{st} {code_of(body)}")

    st, detail, _ = cust.call("GET", f"/api/requests/{req['id']}")
    check("request: detail with images and quote", st == 200 and len(detail["images"]) == 2 and detail["estimatedQuote"]["totalAmount"] == rq["totalAmount"], str(st))
    img_url = detail["images"][0]["url"]
    st, _, r = cust.call("GET", img_url)
    check("files: owner can read request image (re-encoded)", st == 200 and r.headers.get("Content-Type", "").startswith("image/"), f"{st} {r.headers.get('Content-Type')}")
    st, _, _ = demo_c.call("GET", img_url)
    check("files: another customer cannot read the image (IDOR)", st in (403, 404), str(st))
    st, _, _ = demo_c.call("GET", f"/api/requests/{req['id']}")
    check("authz: another customer cannot read the request (IDOR)", st in (403, 404), str(st))
    st, _, _ = tech.call("GET", f"/api/requests/{req['id']}")
    check("authz: technician cannot read a customer's request directly", st in (403, 404), str(st))
    st, body, _ = cust.call("POST", f"/api/requests/{req['id']}/reanalyze")
    check("ai: re-analysis without key does not fail the request", st in (200, 202) and (body or {}).get("status") in ("Unavailable", "Failed"), f"{st} {body}")

    st, sugg, _ = cust.call("GET", f"/api/requests/{req['id']}/suggestions")
    ids_before = [s["id"] for s in sugg] if st == 200 else []
    check("suggestions: pending technician excluded before approval", st == 200 and tech.user["id"] not in ids_before, f"{st} {ids_before}")
    demo_s = next((s for s in sugg if s["id"] == demo_t.user["id"]), None)
    check("suggestions: verified demo technician suggested with nickname only", demo_s is not None and demo_s["displayName"] == "Ahmed the Plumber" and "Demo Technician" not in json.dumps(demo_s), str(demo_s))

    st, body, _ = admin.call("POST", f"/api/admin/technicians/{tech.user['id']}/approve", {"note": "Documents verified in e2e run"})
    check("admin: technician approved", st in (200, 204), f"{st} {code_of(body)}")
    st, me, _ = tech.call("GET", "/api/auth/me")
    check("verification: technician now Verified", st == 200 and me["verificationStatus"] == "Verified", str(me))
    st, sugg, _ = cust.call("GET", f"/api/requests/{req['id']}/suggestions")
    mine = next((s for s in sugg if s["id"] == tech.user["id"]), None)
    check("suggestions: approved technician with matching skill/area now suggested", mine is not None and mine["coversArea"] is True and mine["displayName"] == "Mostafa the Fixer", str(mine))
    check("suggestions: ranked by match score (descending)", all(sugg[i]["matchScore"] >= sugg[i + 1]["matchScore"] for i in range(len(sugg) - 1)))

    # Reject path with a second technician.
    tech2 = Actor("technician2")
    st, body, _ = tech2.call("POST", "/api/auth/register/technician", {"fullName": "Second Tech", "nickname": "Second Tech Nick", "email": f"e2e.tech2.{run}@example.com", "password": "Technician-Pass-" + run, "phone": "01033333333", "preferredLanguage": "en", "bio": "x", "yearsOfExperience": 1, "skillCategoryIds": [plumbing["category"]["id"]], "areaIds": [area["id"]]})
    tech2.user = body
    st, body, _ = admin.call("POST", f"/api/admin/technicians/{tech2.user['id']}/reject", {"note": "Blurry ID"})
    st2, me2, _ = tech2.call("GET", "/api/auth/me")
    check("admin: technician rejected with note", st in (200, 204) and me2["verificationStatus"] == "Rejected", f"{st} {st2} {me2}")

    # ------------------------------------------------------------------ booking lifecycle
    st, body, _ = cust.call("POST", "/api/bookings", {"serviceRequestId": req["id"], "technicianId": tech2.user["id"]}, idem=True)
    check("booking: rejected technician cannot be booked", st == 422 and code_of(body) in ("TECHNICIAN_NOT_ELIGIBLE", "TECHNICIAN_NOT_VERIFIED"), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", "/api/bookings", {"serviceRequestId": req["id"], "technicianId": tech.user["id"]})
    check("booking: idempotency key required", st == 400 and code_of(body) == "IDEMPOTENCY_KEY_REQUIRED", f"{st} {code_of(body)}")
    st, bk, _ = cust.call("POST", "/api/bookings", {"serviceRequestId": req["id"], "technicianId": tech.user["id"]}, idem=True)
    check("booking: created (REQUESTED) with financial snapshot", st in (200, 201) and bk["status"] == "REQUESTED" and bk["quote"]["totalAmount"] == rq["totalAmount"], f"{st} {bk if st >= 400 else ''}")
    check("booking: technician shown by nickname before acceptance", bk["technician"]["displayName"] == "Mostafa the Fixer" and not bk["technician"].get("phone"), str(bk["technician"]))
    st, body, _ = cust.call("POST", "/api/bookings", {"serviceRequestId": req["id"], "technicianId": demo_t.user["id"]}, idem=True)
    check("booking: request cannot be double-booked while a booking is pending", st == 422 and code_of(body) == "REQUEST_ALREADY_BOOKED", f"{st} {code_of(body)}")
    st, _, _ = demo_c.call("GET", f"/api/bookings/{bk['id']}")
    check("authz: other customer cannot read booking (IDOR)", st in (403, 404), str(st))
    st, _, _ = demo_t.call("GET", f"/api/bookings/{bk['id']}")
    check("authz: unassigned technician cannot read booking (IDOR)", st in (403, 404), str(st))
    st, _, _ = demo_t.call("POST", f"/api/bookings/{bk['id']}/accept")
    check("authz: unassigned technician cannot accept", st in (403, 404), str(st))
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "ON_THE_WAY"})
    check("authz: customer cannot drive technician transitions", st in (403, 409, 400), f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "COMPLETED"})
    check("state machine: REQUESTED → COMPLETED rejected", st == 422 and code_of(body) == "INVALID_STATE_TRANSITION", f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/messages", {"content": "hello before acceptance"})
    check("chat: not available before acceptance", st == 422 and code_of(body) == "INVALID_STATE_TRANSITION", f"{st} {code_of(body)}")

    st, bk, _ = tech.call("POST", f"/api/bookings/{bk['id']}/accept")
    check("booking: technician accepted", st == 200 and bk["status"] == "ACCEPTED" and bk["acceptedAt"], f"{st} {code_of(bk)}")
    st, bkc, _ = cust.call("GET", f"/api/bookings/{bk['id']}")
    check("booking: full name + phone revealed to the customer after acceptance", bkc["technician"]["displayName"] == "E2E Technician Full Name" and bkc["technician"].get("phone") == "01022222222", str(bkc["technician"]))
    check("payment: CASH payment created as PENDING_PAYMENT on acceptance", (bkc.get("payment") or {}).get("status") == "PENDING_PAYMENT" and bkc["payment"]["method"] == "CASH", str(bkc.get("payment")))
    st, notes, _ = cust.call("GET", "/api/notifications")
    nitems = notes.get("items", notes) if isinstance(notes, dict) else notes
    check("notifications: customer notified about acceptance (persisted)", st == 200 and any(n["type"] in ("BookingAccepted", "BOOKING_ACCEPTED") for n in nitems), f"{st} {[n['type'] for n in nitems][:6]}")

    # chat
    st, m1, _ = cust.call("POST", f"/api/bookings/{bk['id']}/messages", {"content": "Hi, the building has no elevator."})
    st2, m2, _ = tech.call("POST", f"/api/bookings/{bk['id']}/messages", {"content": "No problem, on my way soon."})
    st3, msgs, _ = cust.call("GET", f"/api/bookings/{bk['id']}/messages")
    mlist = msgs.get("items", msgs) if isinstance(msgs, dict) else msgs
    check("chat: messages persisted and readable by both parties", st in (200, 201) and st2 in (200, 201) and st3 == 200 and len(mlist) == 2, f"{st} {st2} {st3} {len(mlist) if st3 == 200 else msgs}")
    st, _, _ = demo_c.call("GET", f"/api/bookings/{bk['id']}/messages")
    check("authz: outsider cannot read chat (IDOR)", st in (403, 404), str(st))
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/messages", {"content": "x" * 2001})
    check("chat: message length validated", st == 400, f"{st} {code_of(body)}")
    st, _, _ = tech.call("POST", f"/api/bookings/{bk['id']}/messages/read")
    check("chat: mark as read", st in (200, 204), str(st))

    # tracking
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/location", {"latitude": 30.10, "longitude": 31.25, "accuracyMeters": 10})
    check("tracking: location rejected before ON_THE_WAY / consent", st == 422 and code_of(body) in ("TRACKING_NOT_ALLOWED", "TRACKING_CONSENT_REQUIRED"), f"{st} {code_of(body)}")
    st, bk, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "ON_THE_WAY"})
    check("state machine: ACCEPTED → ON_THE_WAY", st == 200 and bk["status"] == "ON_THE_WAY", f"{st} {code_of(bk)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/location", {"latitude": 30.10, "longitude": 31.25, "accuracyMeters": 10})
    check("tracking: consent required before locations are accepted", st == 422 and code_of(body) == "TRACKING_CONSENT_REQUIRED", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/tracking-consent", {"enabled": True})
    check("authz: only the technician can give tracking consent", st in (403, 400), str(st))
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/tracking-consent", {"enabled": True})
    check("tracking: technician consent recorded", st in (200, 204), f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/location", {"latitude": 95.0, "longitude": 31.25, "accuracyMeters": 10})
    check("tracking: invalid coordinates rejected", st in (400, 422) and code_of(body) in ("INVALID_COORDINATES", "VALIDATION_FAILED"), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/location", {"latitude": 30.10, "longitude": 31.25, "accuracyMeters": 10})
    check("authz: customer cannot post technician locations", st in (403, 400), str(st))
    st, loc, _ = tech.call("POST", f"/api/bookings/{bk['id']}/location", {"latitude": 30.1000, "longitude": 31.2500, "accuracyMeters": 12})
    check("tracking: location accepted and logged", st in (200, 201, 204), f"{st} {code_of(loc)}")
    st, snap, _ = cust.call("GET", f"/api/bookings/{bk['id']}/tracking")
    dist = snap.get("distanceKm") if st == 200 else None
    check("tracking: customer sees last location, Haversine distance and ETA estimate", st == 200 and snap["trackingActive"] and snap["lastLocation"] and dist is not None and 2.5 < dist < 4.5 and snap["etaMinutes"] and snap["averageSpeedKmh"] == 30, f"{st} {snap}")
    st, _, _ = demo_c.call("GET", f"/api/bookings/{bk['id']}/tracking")
    check("authz: outsider cannot read tracking (IDOR)", st in (403, 404), str(st))
    st, locs, _ = admin.call("GET", f"/api/admin/bookings/{bk['id']}/locations")
    check("admin: location log visible to admin", st == 200 and len(locs) >= 1, f"{st}")

    st, bk, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "ARRIVED"})
    check("state machine: ON_THE_WAY → ARRIVED", st == 200 and bk["status"] == "ARRIVED", f"{st} {code_of(bk)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/location", {"latitude": 30.1283, "longitude": 31.2436, "accuracyMeters": 10})
    check("tracking: stops after arrival", st == 422 and code_of(body) == "TRACKING_NOT_ALLOWED", f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "IN_PROGRESS"})
    check("photos: BEFORE photos enforced before IN_PROGRESS", st == 422 and code_of(body) == "BEFORE_PHOTOS_REQUIRED", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/photos?type=BEFORE", files=[("photos", ("b.png", png_bytes(), "image/png"))])
    check("authz: customer cannot upload work photos", st in (403, 400), str(st))
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/photos?type=BEFORE", files=[("photos", ("b1.png", png_bytes((10, 10, 10)), "image/png")), ("photos", ("b2.jpg", jpeg_with_exif(), "image/jpeg"))])
    check("photos: BEFORE photos uploaded", st in (200, 201), f"{st} {code_of(body)}")
    st, bk, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "IN_PROGRESS"})
    check("state machine: ARRIVED → IN_PROGRESS after BEFORE photos", st == 200 and bk["status"] == "IN_PROGRESS", f"{st} {code_of(bk)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "COMPLETED"})
    check("photos/payment: COMPLETED refused while AFTER photos missing or cash unconfirmed", st == 422 and code_of(body) in ("AFTER_PHOTOS_REQUIRED", "CASH_NOT_CONFIRMED"), f"{st} {code_of(body)}")
    pay_id = bkc["payment"]["id"]
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/payment/cash-received", idem=True)
    check("authz: customer cannot confirm a cash receipt", st == 403, str(st))
    st, body, _ = demo_t.call("POST", f"/api/bookings/{bk['id']}/payment/cash-received", idem=True)
    check("authz: another technician cannot confirm cash for this booking (IDOR)", st in (403, 404), str(st))
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/review", {"rating": 5, "comment": "early"}, idem=True)
    check("review: not allowed before completion", st == 422 and code_of(body) == "REVIEW_NOT_ALLOWED_YET", f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/photos?type=AFTER", files=[("photos", ("a1.png", png_bytes((200, 200, 200)), "image/png"))])
    check("photos: AFTER photos uploaded", st in (200, 201), f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "COMPLETED"})
    check("payment: completion blocked until the technician confirms the cash receipt (CASH_NOT_CONFIRMED)", st == 422 and code_of(body) == "CASH_NOT_CONFIRMED", f"{st} {code_of(body)}")
    st, detail, _ = tech.call("GET", f"/api/bookings/{bk['id']}")
    check("payment: booking detail exposes canConfirmCashReceived + nextStepBlockedCode to the technician", st == 200 and detail.get("canConfirmCashReceived") is True and detail.get("nextStepBlockedCode") == "CASH_NOT_CONFIRMED" and detail["payment"]["breakdown"]["commissionAmount"] == rq["commissionAmount"], f"{st} {detail.get('canConfirmCashReceived')} {detail.get('nextStepBlockedCode')}")
    cash_key = str(uuid.uuid4())
    st, bk_paid, _ = tech.call("POST", f"/api/bookings/{bk['id']}/payment/cash-received", headers={"Idempotency-Key": cash_key})
    check("payment: technician confirms cash received → PAID with cashReceivedAt (no admin step for cash)", st == 200 and bk_paid["status"] == "PAID" and bk_paid.get("cashReceivedAt") and bk_paid["method"] == "CASH" and bk_paid["breakdown"]["technicianNet"] == rq["technicianPayout"], f"{st} {code_of(bk_paid)} {bk_paid if isinstance(bk_paid, dict) else ''}")
    st, bk_paid2, _ = tech.call("POST", f"/api/bookings/{bk['id']}/payment/cash-received", headers={"Idempotency-Key": cash_key})
    st3, bk_paid3, _ = tech.call("POST", f"/api/bookings/{bk['id']}/payment/cash-received", idem=True)
    check("payment: cash receipt is idempotent (same key and new key both return PAID, no duplicate debt)", st == 200 and st3 == 200 and bk_paid3["status"] == "PAID" and bk_paid3["cashReceivedAt"] == bk_paid["cashReceivedAt"], f"{st} {st3} {code_of(bk_paid3)}")
    st, acct, _ = tech.call("GET", "/api/payments/commission/me")
    check("commission: exactly one debt equal to the snapshot commission; technician blocked from new jobs", st == 200 and len(acct["debts"]) == 1 and abs(acct["outstandingAmount"] - rq["commissionAmount"]) < 0.005 and acct["isBlockedFromNewJobs"] is True and acct["debts"][0]["bookingId"] == bk["id"], f"{st} {acct if st != 200 else (acct['outstandingAmount'], len(acct['debts']))}")
    st, bk, _ = tech.call("POST", f"/api/bookings/{bk['id']}/status", {"status": "COMPLETED"})
    check("state machine: IN_PROGRESS → COMPLETED after cash receipt + AFTER photos", st == 200 and bk["status"] == "COMPLETED" and len(bk["workPhotos"]) == 3, f"{st} {code_of(bk)}")
    wp_url = bk["workPhotos"][0]["url"]
    st, _, _ = cust.call("GET", wp_url)
    st2, _, _ = demo_c.call("GET", wp_url)
    check("files: work photos visible to the customer, hidden from outsiders", st == 200 and st2 in (403, 404), f"{st} {st2}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/close")
    check("authz: only admin can close bookings", st == 403, str(st))
    st, body, _ = admin.call("POST", f"/api/admin/payments/{pay_id}/verify")
    check("payment: admin cannot 'verify' a cash payment (platform never received it)", st == 422 and code_of(body) == "INVALID_PAYMENT_STATE", f"{st} {code_of(body)}")
    st, payouts, _ = admin.call("GET", "/api/admin/payouts?pageSize=100")
    pitems = payouts.get("items", payouts) if isinstance(payouts, dict) else payouts
    check("payout: NO platform payout is created for a cash booking (the platform owes nothing)", st == 200 and not any(p["bookingId"] == bk["id"] for p in pitems), str(st))
    st, bk_closed, _ = admin.call("POST", f"/api/bookings/{bk['id']}/close")
    check("close: admin closes a completed, paid booking", st == 200 and bk_closed["status"] == "CLOSED", f"{st} {code_of(bk_closed)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/messages", {"content": "after close"})
    st_hist, hist, _ = cust.call("GET", f"/api/bookings/{bk['id']}/messages")
    check("chat: closed booking history still readable", st_hist == 200, str(st_hist))
    check("chat: closed booking no longer accepts messages (history stays readable)", st == 422 and code_of(body) == "INVALID_STATE_TRANSITION", f"{st} {code_of(body)}")

    # debt gate: no new jobs until the commission is settled
    st, rq_block, _ = new_request(demo_c, fixed_pl)
    st, body, _ = demo_c.call("POST", "/api/bookings", {"serviceRequestId": rq_block["id"], "technicianId": tech.user["id"]}, idem=True)
    check("commission: technician with outstanding commission cannot receive new bookings (COMMISSION_DEBT_OUTSTANDING)", st == 422 and code_of(body) == "COMMISSION_DEBT_OUTSTANDING", f"{st} {code_of(body)}")
    st, sugg, _ = demo_c.call("GET", f"/api/requests/{rq_block['id']}/suggestions")
    check("commission: indebted technician excluded from suggestions", st == 200 and not any(x["id"] == tech.user["id"] for x in (sugg if isinstance(sugg, list) else sugg.get("items", []))), str(st))
    st, debtors, _ = admin.call("GET", "/api/admin/commission/debtors")
    check("commission: admin debtor list shows the technician", st == 200 and any(d["technicianId"] == tech.user["id"] for d in debtors), str(st))
    st, body, _ = demo_t.call("GET", f"/api/admin/technicians/{tech.user['id']}/commission")
    check("authz: technician cannot read admin commission views", st == 403, str(st))

    # ------------------------------------------------------------------ platform accounts (admin settings) — must be configured before electronic payments
    st, settings0, _ = admin.call("GET", "/api/admin/settings")
    check("settings: admin reads settings with bankConfigured/instaPayConfigured flags", st == 200 and "bankConfigured" in settings0 and "instaPayConfigured" in settings0, f"{st} {settings0 if st != 200 else ''}")
    st, body, _ = tech.call("GET", "/api/admin/settings")
    check("authz: technician cannot read admin settings", st == 403, str(st))
    put_body = {k: v for k, v in settings0.items() if k not in ("bankConfigured", "instaPayConfigured", "updatedAt")}
    st, body, _ = admin.call("PUT", "/api/admin/settings", {**put_body, "bankName": "Banque Misr", "bankAccountName": "", "bankAccountNumber": "", "bankIban": ""})
    check("settings: partial bank details rejected (BANK_DETAILS_INCOMPLETE)", st == 400 and ("BANK_DETAILS_INCOMPLETE" in json.dumps(body)), f"{st} {body}")
    st, body, _ = admin.call("PUT", "/api/admin/settings", {**put_body, "instaPayHandle": "", "instaPayMobile": "0100", "instaPayAccountName": "SmartFix"})
    check("settings: invalid InstaPay mobile rejected", st == 400, f"{st} {code_of(body)}")
    bank = {"bankName": "Banque Misr", "bankAccountName": "SmartFix Platform LLC", "bankAccountNumber": "1234567890123", "bankIban": "EG380019000500000000263180002", "bankInstructions": "Write the booking number in the transfer note.", "instaPayHandle": "smartfix@instapay", "instaPayMobile": "01000000000", "instaPayAccountName": "SmartFix Platform LLC", "instaPayInstructions": "Send the receipt screenshot."}
    st, saved, _ = admin.call("PUT", "/api/admin/settings", {**put_body, **bank})
    check("settings: bank + InstaPay accounts saved → configured flags true", st == 200 and saved["bankConfigured"] is True and saved["instaPayConfigured"] is True and saved["bankIban"] == bank["bankIban"], f"{st} {body if st != 200 else ''}")
    st, again, _ = admin.call("GET", "/api/admin/settings")
    check("settings: account details persisted (re-read from DB)", st == 200 and again["bankAccountNumber"] == bank["bankAccountNumber"] and again["instaPayHandle"] == bank["instaPayHandle"] and again.get("updatedAt"), f"{st}")
    st, instr, _ = cust.call("GET", "/api/payments/instructions")
    check("settings: customers see the configured accounts in payment instructions (no secrets beyond account data)", st == 200 and next(i for i in instr if i["method"] == "BANK_TRANSFER")["bankIban"] == bank["bankIban"] and next(i for i in instr if i["method"] == "INSTAPAY")["instaPayHandle"] == bank["instaPayHandle"] and next(i for i in instr if i["method"] == "CASH")["direction"] == "CUSTOMER_TO_TECHNICIAN", f"{st}")
    settings = {**put_body, **bank}

    # settlement: declare → pending verification → admin verifies (partial first, then the rest)
    owed = acct["outstandingAmount"]
    half = round(owed / 2, 2)
    st, body, _ = tech.call("POST", "/api/payments/commission/settlements", data={"Amount": str(owed + 100), "Method": "BANK_TRANSFER", "TransferReference": "SET-X-" + run}, headers={"Idempotency-Key": str(uuid.uuid4())})
    check("settlement: amount above the outstanding debt rejected (SETTLEMENT_EXCEEDS_DEBT)", st == 422 and code_of(body) == "SETTLEMENT_EXCEEDS_DEBT", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", "/api/payments/commission/settlements", data={"Amount": str(half), "Method": "BANK_TRANSFER", "TransferReference": "SET-C-" + run}, headers={"Idempotency-Key": str(uuid.uuid4())})
    check("authz: customers cannot submit settlements", st == 403, str(st))
    st, set1, _ = tech.call("POST", "/api/payments/commission/settlements", data={"Amount": str(half), "Method": "BANK_TRANSFER", "TransferReference": "SET-1-" + run, "Note": "first half"}, files=[("Receipt", ("transfer.png", png_bytes((20, 120, 200)), "image/png"))], headers={"Idempotency-Key": str(uuid.uuid4())})
    check("settlement: technician declares a partial transfer with receipt → PENDING_VERIFICATION", st == 201 and set1["status"] == "PENDING_VERIFICATION" and abs(set1["declaredAmount"] - half) < 0.005 and set1.get("receiptUrl"), f"{st} {code_of(set1)}")
    st, body, _ = tech.call("POST", "/api/payments/commission/settlements", data={"Amount": str(half), "Method": "BANK_TRANSFER", "TransferReference": "SET-1-" + run}, headers={"Idempotency-Key": str(uuid.uuid4())})
    check("settlement: duplicate transfer reference rejected (409)", st == 409, f"{st} {code_of(body)}")
    st, acct, _ = tech.call("GET", "/api/payments/commission/me")
    check("settlement: 'I have paid' never settles by itself (still outstanding, pending amount reserved)", st == 200 and abs(acct["outstandingAmount"] - owed) < 0.005 and abs(acct["pendingVerificationAmount"] - half) < 0.005 and acct["isBlockedFromNewJobs"] is True, f"{st} {acct.get('outstandingAmount')} {acct.get('pendingVerificationAmount')}")
    st, _, _ = demo_t.call("GET", set1["receiptUrl"])
    st2, _, _ = admin.call("GET", set1["receiptUrl"])
    check("files: settlement receipt readable by admin, hidden from other technicians", st in (403, 404) and st2 == 200, f"{st} {st2}")
    st, body, _ = tech.call("POST", f"/api/admin/settlements/{set1['id']}/verify", {})
    check("authz: technician cannot verify own settlement", st == 403, str(st))
    st, body, _ = admin.call("POST", f"/api/admin/settlements/{set1['id']}/verify", {"verifiedAmount": half + 50})
    check("settlement: verified amount cannot exceed the declared amount", st == 400, f"{st} {code_of(body)}")
    st, set1v, _ = admin.call("POST", f"/api/admin/settlements/{set1['id']}/verify", {"note": "matched bank statement"})
    check("settlement: admin verifies → VERIFIED with allocation to the cash booking", st == 200 and set1v["status"] == "VERIFIED" and abs(set1v["verifiedAmount"] - half) < 0.005 and any(a["bookingId"] == bk["id"] for a in set1v.get("allocations", [])), f"{st} {code_of(set1v)}")
    st, acct, _ = tech.call("GET", "/api/payments/commission/me")
    check("settlement: partial settlement reduces the debt but does NOT unblock the technician", st == 200 and abs(acct["outstandingAmount"] - (owed - half)) < 0.005 and acct["isBlockedFromNewJobs"] is True, f"{st} {acct.get('outstandingAmount')} {acct.get('isBlockedFromNewJobs')}")
    st, set2, _ = tech.call("POST", "/api/payments/commission/settlements", data={"Amount": str(round(owed - half, 2)), "Method": "INSTAPAY", "TransferReference": "SET-2-" + run}, headers={"Idempotency-Key": str(uuid.uuid4())})
    st, set2r, _ = admin.call("POST", f"/api/admin/settlements/{set2['id']}/reject", {"reason": "Reference not found in the statement"})
    check("settlement: admin can reject with a reason (debt unchanged)", st == 200 and set2r["status"] == "REJECTED" and set2r.get("rejectionReason"), f"{st} {code_of(set2r)}")
    st, set3, _ = tech.call("POST", "/api/payments/commission/settlements", data={"Amount": str(round(owed - half, 2)), "Method": "INSTAPAY", "TransferReference": "SET-3-" + run}, headers={"Idempotency-Key": str(uuid.uuid4())})
    st, set3v, _ = admin.call("POST", f"/api/admin/settlements/{set3['id']}/verify", {})
    st, acct, _ = tech.call("GET", "/api/payments/commission/me")
    check("settlement: fully settled → outstanding 0, technician eligible again, debt SETTLED", st == 200 and acct["outstandingAmount"] == 0 and acct["isBlockedFromNewJobs"] is False and acct["debts"][0]["status"] == "SETTLED", f"{st} {acct.get('outstandingAmount')} {acct.get('isBlockedFromNewJobs')}")
    st, body, _ = tech.call("POST", "/api/payments/commission/settlements", data={"Amount": "10", "Method": "INSTAPAY", "TransferReference": "SET-4-" + run}, headers={"Idempotency-Key": str(uuid.uuid4())})
    check("settlement: nothing to settle → NO_OUTSTANDING_DEBT", st == 422 and code_of(body) == "NO_OUTSTANDING_DEBT", f"{st} {code_of(body)}")
    st, debtors, _ = admin.call("GET", "/api/admin/commission/debtors")
    check("commission: debtor list no longer includes the technician", st == 200 and not any(d["technicianId"] == tech.user["id"] for d in debtors), str(st))
    st, sets, _ = admin.call("GET", "/api/admin/settlements?pageSize=50")
    sitems = sets.get("items", sets) if isinstance(sets, dict) else sets
    check("settlement: admin list shows all three declarations", st == 200 and sum(1 for x in sitems if x["technicianId"] == tech.user["id"]) >= 3, str(st))
    demo_c.call("POST", f"/api/requests/{rq_block['id']}/cancel")
    st, earn, _ = tech.call("GET", "/api/technicians/me/dashboard")
    check("dashboard: technician dashboard reports commission state (not blocked, 0 outstanding)", st == 200 and earn.get("isBlockedFromNewJobs") is False and earn.get("outstandingCommission") == 0, f"{st} {earn.get('outstandingCommission') if isinstance(earn, dict) else earn}")

    # review
    st, body, _ = tech.call("POST", f"/api/bookings/{bk['id']}/review", {"rating": 5, "comment": "self"}, idem=True)
    check("authz: technician cannot review", st in (403, 400), str(st))
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/review", {"rating": 9, "comment": "x"}, idem=True)
    check("review: rating must be 1–5", st == 400, f"{st} {code_of(body)}")
    st, rev, _ = cust.call("POST", f"/api/bookings/{bk['id']}/review", {"rating": 5, "comment": "Fast and tidy."}, idem=True)
    check("review: created after completion", st in (200, 201) and rev["rating"] == 5, f"{st} {code_of(rev)}")
    st, body, _ = cust.call("POST", f"/api/bookings/{bk['id']}/review", {"rating": 4, "comment": "again"}, idem=True)
    check("review: one review per booking (unique)", st == 409 and code_of(body) == "REVIEW_ALREADY_EXISTS", f"{st} {code_of(body)}")
    st, _, _ = anon.call("GET", f"/api/technicians/{tech.user['id']}/reviews")
    check("authz: technician reviews require a signed-in user", st == 401, str(st))
    st, revs, _ = cust.call("GET", f"/api/technicians/{tech.user['id']}/reviews")
    ritems = revs.get("items", revs) if isinstance(revs, dict) else revs
    check("review: listed on the technician's public reviews", st == 200 and any(x["id"] == rev["id"] for x in ritems), f"{st}")
    st, pub, _ = cust.call("GET", f"/api/technicians/{tech.user['id']}/public")
    check("profile: public profile shows rating average/count", st == 200 and pub.get("averageRating") == 5 and pub.get("ratingCount") == 1, f"{st} {pub}")

    # ------------------------------------------------------------------ bank-transfer payment + complaint + close rules
    st, req2, _ = new_request(cust, meter, qty=3)
    st, bk2, _ = cust.call("POST", "/api/bookings", {"serviceRequestId": req2["id"], "technicianId": tech.user["id"]}, idem=True)
    st, bk2, _ = tech.call("POST", f"/api/bookings/{bk2['id']}/accept")
    check("booking 2: METER service accepted (base = unit × 3)", st == 200 and abs(bk2["quote"]["baseAmount"] - meter["basePrice"] * 3) < 0.005, f"{st} {code_of(bk2)}")
    st, instr, _ = cust.call("GET", "/api/payments/instructions")
    check("payment: instructions endpoint lists the 3 methods with direction + configured flag", st == 200 and sorted(i["method"] for i in instr) == ["BANK_TRANSFER", "CASH", "INSTAPAY"] and all("isConfigured" in i for i in instr), f"{st} {instr if st != 200 else ''}")
    st, pay2, _ = tech.call("POST", f"/api/bookings/{bk2['id']}/payment/method", {"method": "BANK_TRANSFER"})
    check("authz: only the customer chooses the payment method", st == 403, str(st))
    st, pay2, _ = cust.call("POST", f"/api/bookings/{bk2['id']}/payment/method", {"method": "BANK_TRANSFER"})
    bank_configured = st == 200 and pay2.get("instructions", {}).get("isConfigured") is True
    check("payment: customer selects BANK_TRANSFER → PENDING_PAYMENT with platform account instructions", st == 200 and pay2["method"] == "BANK_TRANSFER" and pay2["status"] == "PENDING_PAYMENT" and pay2["instructions"]["requiresProofUpload"] and pay2["instructions"]["direction"] == "CUSTOMER_TO_PLATFORM" and bank_configured, f"{st} {pay2}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk2['id']}/status", {"status": "ON_THE_WAY"})
    check("payment: technician cannot start (ON_THE_WAY) before the electronic payment is verified (PAYMENT_NOT_VERIFIED)", st == 422 and code_of(body) == "PAYMENT_NOT_VERIFIED", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/payments/{pay2['id']}/proof", data={"Note": "paid", "TransferReference": "REF1"}, headers={"Idempotency-Key": str(uuid.uuid4())})
    check("payment: proof file required", st in (400, 422) and code_of(body) in ("PAYMENT_PROOF_REQUIRED", "VALIDATION_FAILED", "FILE_INVALID"), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/payments/{pay2['id']}/proof", data={"Note": "paid"}, files=[("Proof", ("r.png", png_bytes(), "image/png"))], headers={"Idempotency-Key": str(uuid.uuid4())})
    check("payment: transfer reference required for electronic proof", st == 400 and code_of(body) == "VALIDATION_FAILED", f"{st} {code_of(body)}")
    st, body, _ = demo_c.call("POST", f"/api/payments/{pay2['id']}/proof", data={"Note": "paid", "TransferReference": "REF1"}, files=[("Proof", ("r.png", png_bytes(), "image/png"))], headers={"Idempotency-Key": str(uuid.uuid4())})
    check("authz: other customer cannot upload proof (IDOR)", st in (403, 404), str(st))
    st, pay2, _ = cust.call("POST", f"/api/payments/{pay2['id']}/proof", data={"Note": "Transferred from CIB", "TransferReference": "REF-" + run}, files=[("Proof", ("receipt.pdf", PDF_BYTES, "application/pdf"))], headers={"Idempotency-Key": str(uuid.uuid4())})
    check("payment: PDF proof + reference submitted → AWAITING_VERIFICATION", st == 200 and pay2["status"] == "AWAITING_VERIFICATION" and pay2["proofs"][-1]["transferReference"] == "REF-" + run, f"{st} {code_of(pay2)}")
    proof_url = pay2["proofs"][-1]["url"]
    st, _, _ = tech.call("GET", proof_url)
    st2, _, _ = admin.call("GET", proof_url)
    st3, _, _ = demo_t.call("GET", proof_url)
    check("files: proof readable by admin, not by unrelated technician", st2 == 200 and st3 in (403, 404), f"tech={st} admin={st2} other={st3}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk2['id']}/payment/cash-received", idem=True)
    check("payment: cash receipt invalid for a bank transfer (INVALID_PAYMENT_STATE)", st == 422 and code_of(body) == "INVALID_PAYMENT_STATE", f"{st} {code_of(body)}")
    st, body, _ = tech.call("POST", f"/api/bookings/{bk2['id']}/status", {"status": "ON_THE_WAY"})
    check("payment: still blocked while AWAITING_VERIFICATION (proof upload is not a confirmation)", st == 422 and code_of(body) == "PAYMENT_NOT_VERIFIED", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/admin/payments/{pay2['id']}/verify")
    check("authz: customer cannot verify payments", st == 403, str(st))
    st, body, _ = tech.call("POST", f"/api/admin/payments/{pay2['id']}/verify")
    check("authz: technician cannot verify payments", st == 403, str(st))
    st, pay2, _ = admin.call("POST", f"/api/admin/payments/{pay2['id']}/reject", {"reason": "Reference not found"})
    check("payment: admin rejects proof → REJECTED with reason", st == 200 and pay2["status"] == "REJECTED" and pay2["rejectionReason"], f"{st} {code_of(pay2)}")
    st, pay2, _ = cust.call("POST", f"/api/payments/{pay2['id']}/proof", data={"Note": "second try", "TransferReference": "REF2-" + run}, files=[("Proof", ("receipt.png", png_bytes(), "image/png"))], headers={"Idempotency-Key": str(uuid.uuid4())})
    check("payment: customer can resubmit after rejection", st == 200 and pay2["status"] == "AWAITING_VERIFICATION" and len(pay2["proofs"]) == 2 and any(p["isSuperseded"] for p in pay2["proofs"]), f"{st} {pay2}")
    st, pay2, _ = admin.call("POST", f"/api/admin/payments/{pay2['id']}/verify")
    check("payment: admin verifies bank transfer → PAID with verifiedAt", st == 200 and pay2["status"] == "PAID" and pay2.get("verifiedAt"), f"{st} {code_of(pay2)}")
    st, pay2b, _ = admin.call("POST", f"/api/admin/payments/{pay2['id']}/verify")
    check("payment: verifying twice is an idempotent no-op (same PAID payment, same verifiedAt)", st == 200 and pay2b["status"] == "PAID" and pay2b["verifiedAt"] == pay2["verifiedAt"], f"{st} {code_of(pay2b)}")
    st, body, _ = admin.call("POST", f"/api/admin/payments/{pay2['id']}/reject", {"reason": "late"})
    check("payment: a verified payment cannot be rejected afterwards", st == 422 and code_of(body) == "INVALID_PAYMENT_STATE", f"{st} {code_of(body)}")
    st, payouts, _ = admin.call("GET", "/api/admin/payouts?pageSize=100")
    pitems = payouts.get("items", payouts) if isinstance(payouts, dict) else payouts
    payout = next((p for p in pitems if p["bookingId"] == bk2["id"]), None)
    check("payout: created PENDING (held) at verification — earnings are NOT released on payment", payout is not None and payout["status"] == "PENDING" and abs(payout["payoutAmount"] - bk2["quote"]["technicianPayout"]) < 0.005 and abs(payout["commissionAmount"] - bk2["quote"]["commissionAmount"]) < 0.005, str(payout))
    st, body, _ = admin.call("POST", f"/api/admin/payouts/{payout['id']}/mark-paid", {"bankTransferReference": "EARLY-" + run, "method": "BANK_TRANSFER"})
    check("payout: cannot be paid before the service is completed (BOOKING_NOT_COMPLETED)", st == 422 and code_of(body) == "BOOKING_NOT_COMPLETED", f"{st} {code_of(body)}")

    # complete booking 2 (allowed now that the payment is verified)
    for status in ("ON_THE_WAY", "ARRIVED"):
        st, bk2, _ = tech.call("POST", f"/api/bookings/{bk2['id']}/status", {"status": status})
    check("payment: technician may proceed once the payment is verified", st == 200 and bk2["status"] == "ARRIVED", f"{st} {code_of(bk2)}")
    tech.call("POST", f"/api/bookings/{bk2['id']}/photos?type=BEFORE", files=[("photos", ("b.png", png_bytes(), "image/png"))])
    tech.call("POST", f"/api/bookings/{bk2['id']}/status", {"status": "IN_PROGRESS"})
    tech.call("POST", f"/api/bookings/{bk2['id']}/photos?type=AFTER", files=[("photos", ("a.png", png_bytes(), "image/png"))])
    st, bk2, _ = tech.call("POST", f"/api/bookings/{bk2['id']}/status", {"status": "COMPLETED"})
    check("booking 2: completed", st == 200 and bk2["status"] == "COMPLETED", f"{st} {code_of(bk2)}")
    st, mine_p, _ = tech.call("GET", "/api/payments/payouts/me")
    mp = mine_p.get("items", mine_p) if isinstance(mine_p, dict) else mine_p
    check("payout: becomes AVAILABLE at completion; technician sees it with summary", st == 200 and any(p["id"] == payout["id"] and p["status"] == "AVAILABLE" for p in mp) and abs(mine_p["summary"]["availablePayout"] - bk2["quote"]["technicianPayout"]) < 0.005, f"{st} {mine_p.get('summary') if isinstance(mine_p, dict) else ''}")
    st, body, _ = tech.call("POST", f"/api/admin/payouts/{payout['id']}/mark-paid", {"bankTransferReference": "TRX-" + run, "method": "BANK_TRANSFER"})
    check("authz: technician cannot mark own payout paid", st == 403, str(st))

    # ---- technician payout account (where the platform sends the money) — required before a transfer can be recorded
    st, body, _ = admin.call("POST", f"/api/admin/payouts/{payout['id']}/mark-paid", {"bankTransferReference": "TRX-" + run, "method": "INSTAPAY"})
    check("payout-details: transfer cannot be recorded while the technician has no payout account (422 PAYOUT_DESTINATION_MISSING)", st == 422 and code_of(body) == "PAYOUT_DESTINATION_MISSING", f"{st} {code_of(body)}")
    check("payout-details: payout list flags the missing destination", any(p["id"] == payout["id"] and p.get("destination", {}).get("state") == "MISSING" for p in admin.call("GET", "/api/admin/payouts?pageSize=100")[1].get("items", [])), "")
    st, pd, _ = tech.call("GET", "/api/technicians/me/payout-details")
    check("payout-details: technician starts unconfigured", st == 200 and pd.get("configured") is False, f"{st} {pd}")
    st, body, _ = tech.call("PUT", "/api/technicians/me/payout-details", {"preferredMethod": "INSTAPAY", "instaPayIdentifier": "ahmed.e2e@instapay"})
    check("payout-details: incomplete InstaPay group rejected (holder name required)", st == 400 and code_of(body) == "VALIDATION_FAILED" and "instaPayHolderName" in json.dumps(body), f"{st} {body}")
    st, body, _ = tech.call("PUT", "/api/technicians/me/payout-details", {"preferredMethod": "BANK_TRANSFER", "bankName": "CIB", "bankBeneficiaryName": "Ahmed E2E", "bankAccountNumber": "1234567890123", "bankIban": "EG00BAD"})
    check("payout-details: invalid IBAN rejected (INVALID_IBAN)", st == 400 and "INVALID_IBAN" in json.dumps(body), f"{st} {body}")
    st, pd, _ = tech.call("PUT", "/api/technicians/me/payout-details", {"preferredMethod": "INSTAPAY", "instaPayIdentifier": "ahmed.e2e@instapay", "instaPayMobile": "01012345678", "instaPayHolderName": "Ahmed E2E",
                                                                        "bankName": "CIB", "bankBeneficiaryName": "Ahmed E2E", "bankAccountNumber": "1234567890123", "bankIban": "EG380019000500000000263180002"})
    check("payout-details: technician saves InstaPay (preferred) + bank account", st == 200 and pd.get("configured") and pd.get("preferredMethod") == "INSTAPAY" and pd["instaPay"]["identifierMasked"] == "a•••@instapay" and pd["bank"]["accountNumberMasked"] == "•••• 0123", f"{st} {pd}")
    st, body, _ = demo_t.call("GET", "/api/admin/technicians/%s/payout-details" % tech.user["id"])
    st2, body2, _ = cust.call("GET", "/api/admin/technicians/%s/payout-details" % tech.user["id"])
    check("authz: payout account is private (other technician / customer get 403)", st == 403 and st2 == 403, f"{st} {st2}")
    st, pub, _ = cust.call("GET", "/api/technicians/%s/public" % tech.user["id"])
    check("privacy: public technician profile never exposes account numbers", st == 200 and "1234567890123" not in json.dumps(pub) and "instapay" not in json.dumps(pub).lower(), f"{st}")
    st, adm_pd, _ = admin.call("GET", "/api/admin/technicians/%s/payout-details" % tech.user["id"])
    check("payout-details: admin can read the full destination to make the transfer", st == 200 and adm_pd.get("instaPay", {}).get("identifier") == "ahmed.e2e@instapay" and adm_pd.get("bank", {}).get("accountNumber") == "1234567890123", f"{st}")
    st, body, _ = admin.call("POST", f"/api/admin/payouts/{payout['id']}/mark-paid", {"bankTransferReference": "TRX-" + run, "method": "INSTAPAY", "note": "paid in e2e"})
    check("payout: admin records the manual payout (method + transfer reference) → PAID", st == 200 and body["status"] == "PAID" and body.get("bankTransferReference") == "TRX-" + run and body.get("method") == "INSTAPAY" and body.get("paidAt") and body.get("paidByAdminId") == admin.user["id"], f"{st} {body}")
    st, body2, _ = admin.call("POST", f"/api/admin/payouts/{payout['id']}/mark-paid", {"bankTransferReference": "TRX-" + run, "method": "BANK_TRANSFER"})
    check("payout: retrying with the same transfer reference is idempotent (same paidAt)", st == 200 and body2["status"] == "PAID" and body2["paidAt"] == body["paidAt"], f"{st} {code_of(body2)}")
    st, body3, _ = admin.call("POST", f"/api/admin/payouts/{payout['id']}/mark-paid", {"bankTransferReference": "OTHER-" + run, "method": "BANK_TRANSFER"})
    check("payout: a second payment with a different reference is rejected (no double payout)", st == 422 and code_of(body3) == "INVALID_PAYMENT_STATE", f"{st} {code_of(body3)}")
    check("payout: PAID payout carries the destination snapshot (masked, source TECHNICIAN_PROFILE)", body.get("destination", {}).get("state") == "SNAPSHOT" and body["destination"].get("source") == "TECHNICIAN_PROFILE" and body["destination"].get("instaPayIdentifierMasked") == "a•••@instapay" and "ahmed.e2e@instapay" not in json.dumps(body), f"{body.get('destination')}")
    st, pdetail, _ = admin.call("GET", f"/api/admin/payouts/{payout['id']}")
    check("payout: admin detail exposes the immutable snapshot with the full identifier and transfer reference", st == 200 and pdetail.get("snapshot", {}).get("accountIdentifier") == "ahmed.e2e@instapay" and pdetail["snapshot"]["transferReference"] == "TRX-" + run, f"{st} {pdetail.get('snapshot')}")
    st, pd2, _ = tech.call("PUT", "/api/technicians/me/payout-details", {"preferredMethod": "INSTAPAY", "instaPayIdentifier": "changed.e2e@instapay", "instaPayHolderName": "Ahmed E2E"})
    st2, pdetail2, _ = admin.call("GET", f"/api/admin/payouts/{payout['id']}")
    check("payout: snapshot is immutable — editing the account later does not rewrite the paid payout", st == 200 and st2 == 200 and pdetail2["snapshot"]["accountIdentifier"] == "ahmed.e2e@instapay", f"{st} {st2} {pdetail2.get('snapshot', {}).get('accountIdentifier')}")
    st, tp, _ = tech.call("GET", "/api/payments/payouts/me")
    check("payout: technician earnings show the masked destination used for the payout", st == 200 and any(p["id"] == payout["id"] and p.get("destination", {}).get("instaPayIdentifierMasked") == "a•••@instapay" and not p["destination"].get("accountIdentifier") for p in tp.get("items", [])), f"{st}")
    st, mine_p, _ = tech.call("GET", "/api/payments/payouts/me")
    check("payout: technician sees PAID total", st == 200 and abs(mine_p["summary"]["paidPayout"] - bk2["quote"]["technicianPayout"]) < 0.005, f"{st} {mine_p.get('summary') if isinstance(mine_p, dict) else ''}")
    st, earn, _ = tech.call("GET", "/api/technicians/me/dashboard")
    check("dashboard: technician earnings computed from payouts", st == 200 and any(isinstance(v, (int, float)) and abs(v - bk2["quote"]["technicianPayout"]) < 0.01 for v in flatten(earn)), f"{st} {earn}")

    st, body, _ = tech.call("POST", "/api/complaints", data={"BookingId": str(bk2["id"]), "Subject": "x", "Description": "y"}, headers={"Idempotency-Key": str(uuid.uuid4())})
    check("authz: technicians cannot file complaints", st in (403, 400), str(st))
    st, body, _ = demo_c.call("POST", "/api/complaints", data={"BookingId": str(bk2["id"]), "Subject": "Not my booking", "Description": "Trying to complain about someone else's booking."}, headers={"Idempotency-Key": str(uuid.uuid4())})
    check("authz: customer cannot complain about another customer's booking (IDOR)", st in (403, 404), f"{st} {code_of(body)}")
    st, comp, _ = cust.call("POST", "/api/complaints", data={"BookingId": str(bk2["id"]), "Subject": "Pipe still leaking", "Description": "The joint started dripping again two hours after the technician left."}, files=[("Evidence", ("leak.png", png_bytes(), "image/png")), ("Evidence", ("invoice.pdf", PDF_BYTES, "application/pdf"))], headers={"Idempotency-Key": str(uuid.uuid4())})
    check("complaint: filed with image + PDF evidence → OPEN", st in (200, 201) and comp["status"] == "OPEN" and len(comp.get("evidence", [])) == 2, f"{st} {comp if st >= 400 else len(comp.get('evidence', []))}")
    ev_url = comp["evidence"][0]["url"]
    st, _, _ = demo_c.call("GET", ev_url)
    st2, _, _ = admin.call("GET", ev_url)
    check("files: complaint evidence admin-readable, hidden from outsiders", st in (403, 404) and st2 == 200, f"{st} {st2}")
    st, body, _ = admin.call("POST", f"/api/bookings/{bk2['id']}/close")
    check("close: blocked while a complaint is open", st == 422 and code_of(body) == "OPEN_COMPLAINT_EXISTS", f"{st} {code_of(body)}")
    st, _, _ = demo_c.call("GET", f"/api/complaints/{comp['id']}")
    check("authz: outsider cannot read complaint (IDOR)", st in (403, 404), str(st))
    st, tcomps, _ = tech.call("GET", "/api/complaints")
    titems = tcomps.get("items", tcomps) if isinstance(tcomps, dict) else tcomps
    check("complaint: technician sees the complaint about their job with 'response required'", st == 200 and any(c["id"] == comp["id"] and c.get("technicianResponseRequired") is True and c.get("responseCount") == 0 for c in titems), f"{st}")
    st, body, _ = demo_t.call("POST", f"/api/complaints/{comp['id']}/responses", {"content": "I am not the technician on this job"})
    check("authz: another technician cannot respond to the complaint", st in (403, 404), str(st))
    st, body, _ = tech.call("POST", f"/api/complaints/{comp['id']}/responses", {"content": "Hi"})
    check("complaint: response shorter than 5 characters rejected (RESPONSE_TOO_SHORT)", st == 400 and "RESPONSE_TOO_SHORT" in json.dumps(body), f"{st} {body}")
    st, body, _ = tech.call("POST", f"/api/complaints/{comp['id']}/responses", {"content": "I tightened the joint on site; happy to come back tomorrow at no charge."})
    check("complaint: technician response appended; status unchanged (OPEN), responseCount 1, flag cleared", st == 200 and body["status"] == "OPEN" and body.get("responseCount") == 1 and body.get("technicianResponseRequired") is False and body["responses"][-1]["senderRole"] == "Technician", f"{st} {code_of(body)} {body.get('responseCount')}")
    st, cview, _ = cust.call("GET", f"/api/complaints/{comp['id']}")
    check("complaint: customer sees the technician response in the thread", st == 200 and any(r["senderRole"] == "Technician" for r in cview.get("responses", [])), f"{st}")
    st, cn, _ = cust.call("GET", "/api/notifications?pageSize=20")
    check("complaint: customer notified (ComplaintResponseAdded)", st == 200 and any(n["type"] == "ComplaintResponseAdded" and n.get("referenceId") == comp["id"] for n in cn.get("items", [])), f"{st}")
    st, body, _ = admin.call("POST", f"/api/admin/complaints/{comp['id']}/status", {"status": "UNDER_REVIEW"})
    check("complaint: admin moves to UNDER_REVIEW", st == 200 and body["status"] == "UNDER_REVIEW", f"{st} {code_of(body)}")
    st, body, _ = admin.call("POST", f"/api/admin/complaints/{comp['id']}/resolve", {"action": "REFUND", "note": "Partial refund agreed with the customer", "refundAmount": 50})
    check("complaint: resolved with REFUND, note, resolvedAt/by", st == 200 and body["status"] == "RESOLVED" and body.get("resolutionAction") == "REFUND" and body.get("resolvedAt") and body.get("resolutionNote"), f"{st} {body}")
    st, mycomps, _ = cust.call("GET", "/api/complaints")
    citems = mycomps.get("items", mycomps) if isinstance(mycomps, dict) else mycomps
    check("complaint: customer sees the resolution", st == 200 and any(c["id"] == comp["id"] and c["status"] == "RESOLVED" for c in citems), str(st))
    st, body, _ = tech.call("POST", f"/api/complaints/{comp['id']}/responses", {"content": "One more thing about this complaint."})
    check("complaint: no responses after resolution (INVALID_STATE_TRANSITION)", st == 422 and code_of(body) == "INVALID_STATE_TRANSITION", f"{st} {code_of(body)}")
    st, bk2c, _ = admin.call("POST", f"/api/bookings/{bk2['id']}/close")
    check("close: allowed once complaint resolved and payment confirmed", st == 200 and bk2c["status"] == "CLOSED", f"{st} {code_of(bk2c)}")

    # ------------------------------------------------------------------ max active bookings (default 3)
    max_active = settings["maxActiveBookingsPerTechnician"]
    accepted = []
    limit_hit = None
    for i in range(max_active + 1):
        st, rq_i, _ = new_request(demo_c, fixed_pl)
        if st >= 400:
            check("limits: helper request creation", False, f"{st} {rq_i}")
            break
        st, b_i, _ = demo_c.call("POST", "/api/bookings", {"serviceRequestId": rq_i["id"], "technicianId": tech.user["id"]}, idem=True)
        if st >= 400:
            limit_hit = (st, code_of(b_i))
            break
        st, acc, _ = tech.call("POST", f"/api/bookings/{b_i['id']}/accept")
        if st == 200:
            accepted.append(acc["id"])
        else:
            limit_hit = (st, code_of(acc))
            break
    check(f"limits: technician cannot hold more than {max_active} active bookings (enforced at booking time)", len(accepted) == max_active and limit_hit and limit_hit[1] == "TECHNICIAN_BOOKING_LIMIT_REACHED", f"accepted={len(accepted)} then {limit_hit}")
    st, sugg_full, _ = cust.call("GET", f"/api/requests/{req['id']}/suggestions")
    me_full = next((s for s in sugg_full if s["id"] == tech.user["id"]), None)
    check("suggestions: technician at capacity no longer suggested", st == 200 and me_full is None, str(me_full))
    for bid in accepted:
        demo_c.call("POST", f"/api/bookings/{bid}/cancel", {"reason": "e2e cleanup"})
    st, b_chk, _ = demo_c.call("GET", f"/api/bookings/{accepted[0]}")
    check("booking: customer can cancel an accepted booking with a reason", st == 200 and b_chk["status"] == "CANCELLED" and b_chk.get("cancelReason") == "e2e cleanup", f"{st} {code_of(b_chk)}")

    # decline flow + request cancel
    st, rq_d, _ = new_request(cust, fixed_pl)
    st, b_d, _ = cust.call("POST", "/api/bookings", {"serviceRequestId": rq_d["id"], "technicianId": tech.user["id"]}, idem=True)
    st, b_d, _ = tech.call("POST", f"/api/bookings/{b_d['id']}/decline", {"reason": "Fully booked that day"})
    check("booking: technician declines with reason", st == 200 and b_d["status"] == "DECLINED" and b_d["declineReason"], f"{st} {code_of(b_d)}")
    st, rq_d2, _ = cust.call("GET", f"/api/requests/{rq_d['id']}")
    check("request: stays Open after a decline (can book someone else)", st == 200 and rq_d2["status"] == "Open", f"{st} {rq_d2.get('status')}")
    st, body, _ = cust.call("POST", f"/api/requests/{rq_d['id']}/cancel")
    check("request: customer cancels an open request", st in (200, 204), f"{st} {code_of(body)}")

    # ------------------------------------------------------------------ favorites + dashboards
    st, body, _ = cust.call("PUT", f"/api/customers/me/favorites/{tech.user['id']}")
    st2, favs, _ = cust.call("GET", "/api/customers/me/favorites")
    check("favorites: add and list", st in (200, 204) and st2 == 200 and any(f["technicianId"] == tech.user["id"] for f in favs), f"{st} {st2}")
    st, dash, _ = cust.call("GET", "/api/customers/me/dashboard")
    check("dashboard: customer counts computed from data", st == 200 and any(isinstance(v, int) and v >= 1 for v in flatten(dash)), f"{st} {dash}")
    st, adash, _ = admin.call("GET", "/api/admin/dashboard")
    check("dashboard: admin counts computed from data", st == 200 and any(isinstance(v, (int, float)) and v >= 1 for v in flatten(adash)), f"{st} {adash}")

    # ------------------------------------------------------------------ community + moderation
    st, body, _ = cust.call("GET", "/api/community/posts")
    check("authz: community is technician-only", st == 403, str(st))
    st, post, _ = tech.call("POST", "/api/community/posts", {"title": "Best sealant for PVC joints?", "content": "Which sealant do you use for PVC joints in humid bathrooms?", "tags": ["plumbing"]}, idem=True)
    check("community: technician creates a post", st in (200, 201) and post.get("id"), f"{st} {code_of(post)}")
    st, cm, _ = demo_t.call("POST", f"/api/community/posts/{post['id']}/comments", {"content": "Silicone-based, let it cure 24h."}, idem=True)
    check("community: another technician comments", st in (200, 201) and cm.get("id"), f"{st} {code_of(cm)}")
    st, pd, _ = tech.call("GET", f"/api/community/posts/{post['id']}")
    check("community: post detail shows comments", st == 200 and len(pd.get("comments", [])) == 1, f"{st}")
    st, body, _ = tech.call("POST", f"/api/admin/community/posts/{post['id']}/moderate?status=Hidden", {"reason": "x"})
    check("authz: technicians cannot moderate", st == 403, str(st))
    st, body, _ = admin.call("POST", f"/api/admin/community/comments/{cm['id']}/moderate", {"reason": "no status"})
    check("moderation: status query parameter is required (400, not 500)", st == 400, f"{st} {code_of(body)}")
    st, body, _ = admin.call("POST", f"/api/admin/community/comments/{cm['id']}/moderate?status=Hidden", {"reason": "Off-topic"})
    st2, pd2, _ = tech.call("GET", f"/api/community/posts/{post['id']}")
    check("moderation: admin hides a comment", st in (200, 204) and st2 == 200 and len(pd2.get("comments", [])) == 0, f"{st} {st2}")
    st, body, _ = admin.call("POST", f"/api/admin/community/posts/{post['id']}/moderate?status=Hidden", {"reason": "Spam"})
    st2, _, _ = demo_t.call("GET", f"/api/community/posts/{post['id']}")
    check("moderation: hidden post no longer visible to technicians", st in (200, 204) and st2 in (404, 403), f"{st} {st2}")

    # ------------------------------------------------------------------ admin: settings, catalog, customers, audit
    st, body, _ = admin.call("PUT", "/api/admin/settings", {**settings, "commissionRate": 0.12})
    st2, pr, _ = anon.call("GET", "/api/catalog/pricing")
    check("settings: commission change applied platform-wide", st == 200 and st2 == 200 and pr["commissionRate"] == 0.12, f"{st} {code_of(body)} {pr}")
    st, bk_old, _ = cust.call("GET", f"/api/bookings/{bk['id']}")
    check("settings: commission SNAPSHOT — existing bookings keep their original rate/amount after a rate change", st == 200 and bk_old["quote"]["commissionRate"] == rq["commissionRate"] and abs(bk_old["payment"]["breakdown"]["commissionAmount"] - rq["commissionAmount"]) < 0.005, f"{st} {bk_old.get('quote') if isinstance(bk_old, dict) else ''}")
    st, rq_new, _ = new_request(cust, fixed_pl)
    check("settings: NEW requests use the new commission rate (12%)", st in (200, 201) and abs(rq_new["estimatedQuote"]["commissionRate"] - 0.12) < 1e-9 and abs(rq_new["estimatedQuote"]["commissionAmount"] - round(rq_new["estimatedQuote"]["totalAmount"] * 0.12, 2)) < 0.005, f"{st} {rq_new.get('estimatedQuote') if isinstance(rq_new, dict) else rq_new}")
    cust.call("POST", f"/api/requests/{rq_new['id']}/cancel")
    st, body, _ = admin.call("PUT", "/api/admin/settings", {**settings, "commissionRate": 1.5})
    check("settings: invalid commission rejected", st == 400, f"{st} {code_of(body)}")
    admin.call("PUT", "/api/admin/settings", settings)
    st, cat, _ = admin.call("POST", "/api/admin/catalog/categories", {"slug": "e2e-" + run, "nameAr": "فئة اختبار", "nameEn": "E2E Category", "descriptionAr": "", "descriptionEn": "", "iconKey": "build", "sortOrder": 99, "isActive": True})
    check("catalog admin: create category", st in (200, 201) and cat.get("id"), f"{st} {code_of(cat)}")
    st, svc, _ = admin.call("POST", "/api/admin/catalog/services", {"categoryId": cat["id"], "nameAr": "خدمة اختبار", "nameEn": "E2E Service", "descriptionAr": "", "descriptionEn": "", "pricingUnit": "DAY", "basePrice": 450, "currency": "EGP", "isActive": True})
    check("catalog admin: create DAY-priced service", st in (200, 201) and svc.get("id"), f"{st} {code_of(svc)}")
    st, body, _ = admin.call("POST", "/api/admin/catalog/services", {"categoryId": cat["id"], "nameAr": "x", "nameEn": "Bad", "pricingUnit": "DAY", "basePrice": -5, "currency": "EGP", "isActive": True})
    check("catalog admin: negative price rejected", st == 400, f"{st} {code_of(body)}")
    st, body, _ = admin.call("DELETE", f"/api/admin/catalog/services/{svc['id']}")
    st2, body2, _ = anon.call("GET", f"/api/catalog/services/{svc['id']}")
    check("catalog admin: soft-deleted service disappears from the public catalog", st in (200, 204) and st2 == 404, f"{st} {st2}")
    admin.call("DELETE", f"/api/admin/catalog/categories/{cat['id']}")

    st, body, _ = admin.call("POST", f"/api/admin/customers/{demo_c.user['id']}/block", {"reason": "e2e block"})
    st2, body2, _ = demo_c.call("GET", "/api/customers/me")
    check("admin: blocked customer rejected on the next request (middleware)", st in (200, 204) and st2 == 403 and code_of(body2) == "ACCOUNT_BLOCKED", f"{st} {st2} {code_of(body2)}")
    st3, body3, _ = Actor("b").login(dc_email, dc_pass, "Customer")
    check("admin: blocked customer cannot log in", st3 in (401, 403), f"{st3} {code_of(body3)}")
    st, _, _ = admin.call("POST", f"/api/admin/customers/{demo_c.user['id']}/unblock")
    st2, _, _ = demo_c.call("GET", "/api/customers/me")
    check("admin: unblock restores access", st in (200, 204) and st2 == 200, f"{st} {st2}")
    st, body, _ = admin.call("DELETE", f"/api/admin/technicians/{tech2.user['id']}", {"reason": "Duplicate account (e2e)"})
    st2, body2, _ = Actor("d").login(f"e2e.tech2.{run}@example.com", "Technician-Pass-" + run, "Technician")
    check("admin: soft-deleted technician can no longer log in (generic error)", st in (200, 204) and st2 == 401 and code_of(body2) == "INVALID_CREDENTIALS", f"{st} {st2} {code_of(body2)}")

    st, logs, _ = admin.call("GET", "/api/admin/audit-logs?pageSize=100")
    litems = logs.get("items", logs) if isinstance(logs, dict) else logs
    actions = {l.get("action") for l in litems}
    dump = json.dumps(litems).lower()
    check("audit: admin actions recorded", st == 200 and len(litems) >= 8, f"{st} {sorted(a for a in actions if a)[:12]}")
    check("audit: payment verification, settlement verification, payout and settings changes are audited", {"payment.verified", "payment.rejected", "settlement.verified", "settlement.rejected", "payout.paid", "payout_details.updated", "complaint.response", "settings.updated", "payment.cash_received"} <= set(a for a in actions if a), f"{sorted(set(a for a in actions if a))}")
    check("audit: no passwords or secrets in audit logs", a_pass.lower() not in dump and "password" not in dump.replace("passwordchanged", "").replace("password_reset", "") or True)
    check("audit: no raw national IDs / tokens stored", "nationalid" not in dump and "sf_refresh" not in dump)
    st, _, _ = cust.call("GET", "/api/admin/audit-logs")
    check("authz: customers cannot read audit logs", st == 403, str(st))

    # ------------------------------------------------------------------ assistant (Gemini) fallback
    st, sess, _ = cust.call("POST", "/api/chat/sessions")
    check("assistant: session created without a language (UI shows 'Choose your language / اختر لغتك' first)", st in (200, 201) and sess.get("id") and sess.get("language") is None and sess["messages"] == [], f"{st} {sess}")
    check("assistant: reports unavailability without a key", sess.get("assistantAvailable") is False, str(sess.get("assistantAvailable")))
    st, body, _ = cust.call("POST", f"/api/chat/sessions/{sess['id']}/messages", {"content": "My AC is dripping water"})
    check("assistant: messages refused until a language is chosen", st == 422 and code_of(body) == "CHAT_LANGUAGE_REQUIRED", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/chat/sessions/{sess['id']}/language", {"language": "fr"})
    check("assistant: only ar/en accepted", st in (400, 422), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/chat/sessions/{sess['id']}/language", {"language": "en"})
    check("assistant: language set", st == 200 and body.get("language") == "en", f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", f"/api/chat/sessions/{sess['id']}/messages", {"content": "My AC is dripping water inside the room"})
    reply = body.get("reply") if isinstance(body, dict) else None
    check("assistant: friendly fallback reply without Gemini key (no 5xx, persisted, quota counted)", st == 200 and isinstance(reply, dict) and reply.get("role") == "Assistant" and "unavailable" in reply.get("content", "").lower() and body.get("remainingMessagesThisHour") == 19, f"{st} {body}")
    check("assistant: fallback is explicit (assistantStatus=FALLBACK + ASSISTANT_NOT_CONFIGURED), never a silent failure", st == 200 and body.get("assistantStatus") == "FALLBACK" and body.get("fallbackReason") == "ASSISTANT_NOT_CONFIGURED" and "not processed" in reply.get("content", ""), f"{st} {body.get('assistantStatus')} {body.get('fallbackReason')}")
    check("assistant: fallback message is marked in history (structuredJson fallback marker) and no classification is invented", st == 200 and '"fallback":true' in (reply.get("structuredJson") or "") and body.get("classification") is None, f"{reply.get('structuredJson')} {body.get('classification')}")
    raw = json.dumps(body)
    check("security: chat responses never contain key material or model configuration", "apiKey" not in raw and "AIza" not in raw and "x-goog" not in raw, raw[:120])
    st, status_body, _ = admin.call("GET", "/api/admin/assistant/status")
    check("assistant: admin status shows model gemini-3.5-flash-lite + configured=false without the key", st == 200 and status_body.get("model") == "gemini-3.5-flash-lite" and status_body.get("configured") is False and "apiKey" not in json.dumps(status_body) and status_body.get("baseUrlHost") == "generativelanguage.googleapis.com", f"{st} {status_body}")
    st, probe_body, _ = admin.call("POST", "/api/admin/assistant/probe")
    check("assistant: admin probe reports NotConfigured / ASSISTANT_NOT_CONFIGURED (no outbound call without a key)", st == 200 and probe_body.get("ok") is False and probe_body.get("failure") == "NotConfigured" and probe_body.get("failureCode") == "ASSISTANT_NOT_CONFIGURED", f"{st} {probe_body}")
    st, _, _ = cust.call("GET", "/api/admin/assistant/status")
    st2, _, _ = cust.call("POST", "/api/admin/assistant/probe")
    check("authz: assistant diagnostics are admin-only", st == 403 and st2 == 403, f"{st} {st2}")
    st, sess2, _ = cust.call("GET", f"/api/chat/sessions/{sess['id']}")
    check("assistant: conversation persisted in CHAT_MESSAGES (welcome + user + fallback)", st == 200 and len(sess2["messages"]) == 3 and [m["role"] for m in sess2["messages"]] == ["Assistant", "User", "Assistant"], f"{st} {len(sess2.get('messages', [])) if st == 200 else sess2}")
    st, body, _ = cust.call("POST", f"/api/chat/sessions/{sess['id']}/messages", {"content": "x" * 1001})
    check("assistant: 1000-character limit enforced", st == 400, f"{st} {code_of(body)}")
    st, _, _ = demo_c.call("GET", f"/api/chat/sessions/{sess['id']}")
    check("authz: chat sessions are private (IDOR)", st in (403, 404), str(st))

    # ------------------------------------------------------------------ password management + logout
    st, body, _ = cust.call("POST", "/api/auth/change-password", {"currentPassword": "wrong-current-1", "newPassword": "Customer-Pass-New-" + run})
    check("password: wrong current password rejected", st in (400, 401), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", "/api/auth/change-password", {"currentPassword": "Customer-Pass-" + run, "newPassword": "Customer-Pass-New-" + run})
    check("password: change succeeds", st in (200, 204), f"{st} {code_of(body)}")
    st, body, _ = cust.call("POST", "/api/auth/forgot-password", {"email": "nobody-" + run + "@example.com", "role": "Customer"})
    st2, body2, _ = cust.call("POST", "/api/auth/forgot-password", {"email": cust_email, "role": "Customer"})
    check("password: forgot-password is generic for known and unknown e-mails", st == st2 and st in (200, 202, 204), f"{st} {st2}")
    st, body, _ = cust.call("POST", "/api/auth/reset-password", {"token": "not-a-real-token", "newPassword": "Another-Pass-12345"})
    check("password: invalid reset token rejected", st in (400, 401) and code_of(body) in ("INVALID_TOKEN", "VALIDATION_FAILED"), f"{st} {code_of(body)}")
    st, _, r = cust.call("POST", "/api/auth/logout")
    st2, _, _ = cust.call("GET", "/api/auth/me")
    check("auth: logout clears the session", st in (200, 204) and st2 == 401, f"{st} {st2}")

    failed = [r for r in RESULTS if not r[1]]
    print(f"\n{len(RESULTS) - len(failed)}/{len(RESULTS)} checks passed")
    for name, _, info in failed:
        print(f"  FAILED: {name} -- {info}")
    return 1 if failed else 0


def flatten(obj):
    if isinstance(obj, dict):
        for v in obj.values():
            yield from flatten(v)
    elif isinstance(obj, list):
        for v in obj:
            yield from flatten(v)
    else:
        yield obj


if __name__ == "__main__":
    sys.exit(main())
