# SmartFix — Egyptian home-maintenance marketplace

SmartFix connects customers who need home maintenance (plumbing, electrical, AC, carpentry, painting, …)
with verified independent technicians across Egypt. It is a full-stack monorepo:

| Folder | Contents |
| --- | --- |
| `frontend/` | React 18 + TypeScript + Vite + MUI single-page app with three portals (`/customer`, `/technician`, `/admin`), Arabic (RTL) + English, light/dark theme. See `frontend/README.md`. |
| `backend/` | ASP.NET Core 8 Web API, Clean Architecture (Domain / Application / Infrastructure / Api), EF Core 8 + SQL Server 2022, SignalR hubs, xUnit tests. See `backend/README.md`. |
| `ml-model/` | Contract (`POST /predict`) for an optional external service classifier. **No model is shipped**; see `ml-model/README.md`. |
| `schema.sql` | Idempotent SQL Server script generated from the EF Core migrations `InitialCreate` + `PaymentRedesign` (39 tables + migration history, constraints, indexes, legacy payment-status mapping). |
| `docker-compose.yml`, `.env.example` | One-command local stack: SQL Server 2022 → API → nginx serving the SPA and proxying `/api`, `/hubs`. |

---

## Table of contents

1. [Features](#features)
2. [Architecture](#architecture)
3. [Quick start with Docker Compose](#quick-start-with-docker-compose)
4. [Running without Docker](#running-without-docker)
5. [Demo accounts](#demo-accounts)
6. [Usage walkthrough](#usage-walkthrough)
7. [API overview](#api-overview)
8. [Configuration reference](#configuration-reference)
9. [Testing](#testing)
10. [Security](#security)
11. [Design decisions](#design-decisions)
12. [Troubleshooting](#troubleshooting)
13. [What is intentionally not implemented](#what-is-intentionally-not-implemented)
14. [License](#license)

---

## Features

**Customers**
- Register / log in, bilingual UI (العربية / English) with full RTL support, light & dark mode.
- Browse the service catalogue (8 categories, 42 seeded services priced in EGP by `DAY`, `METER`, `PIECE` or `FIXED`).
- Create service requests with description, up to 5 photos, governorate/area (27 governorates seeded from the DB),
  a map pin (Leaflet / OpenStreetMap), preferred date, quantity and an *urgent* option (+10 %, configurable).
  A live price quote is shown before submitting.
- Optional AI analysis of the request (Gemini) stored in `AI_ANALYSES` and validated against the real catalogue.
- Ranked technician suggestions (verified, active, with free capacity; nickname only until acceptance).
- Booking lifecycle with real-time chat, live GPS tracking of the technician while *on the way* (distance + ETA
  labelled as an estimate), before/after work photos, manual payment (cash / bank transfer / InstaPay with proof upload),
  reviews (one per booking) and complaints with evidence.
- Favourite technicians, notifications (persisted + pushed over SignalR), a plain support assistant (Gemini-backed
  chatbot, language chosen first, graceful fallback when no key is configured).

**Technicians**
- Registration with skills and service areas; identity verification (profile photo, national ID front/back, certificates)
  reviewed by an admin before the technician becomes bookable.
- Job inbox, accept/decline, state machine `ACCEPTED → ON_THE_WAY → ARRIVED → IN_PROGRESS → COMPLETED`
  (before photos required to start, after photos required to complete), max 3 concurrent active bookings (configurable).
- GPS sharing with explicit consent (browser `watchPosition`, throttled 5 s / 20 m, validated server-side, 7-day retention).
- Earnings & payouts (platform commission 10 %, configurable), reviews, a technician community (posts/comments).
- **Payout Account Details** on the profile: an InstaPay address and/or a bank account (holder name, bank, account
  number, optional IBAN) with a preferred method. Identifiers are encrypted at rest (ASP.NET Data Protection) and are
  visible only to the technician and administrators — never to customers. Earnings show the masked destination of each payout.
- **Complaints portal** (`/technician/complaints`): complaints filed about the technician's jobs with a response
  thread. The technician can reply (append-only) but cannot edit, close or delete a complaint; everyone involved is notified.

**Admins**
- Dashboard with real counts, technician verification queue, customer & technician management (block / unblock /
  soft delete with reasons), bookings (admin-only `CLOSED`), payments (confirm / reject proof), payouts (the exact
  destination account is shown before the transfer is recorded; a missing account blocks the record with
  `PAYOUT_DESTINATION_MISSING` unless the admin enters the destination used; an immutable destination snapshot is stored
  with every paid payout), complaints (response thread + refund / penalty / block + resolution note), catalogue & governorate/area management,
  community moderation, platform settings (commission, urgent fee, bank/InstaPay details, booking limits, ETA speed),
  audit log viewer. Admin accounts are created only via CLI or environment seeding — never through the public UI.

---

## Architecture

```
browser ──HTTPS──▶ nginx (SPA + reverse proxy)  ──▶  ASP.NET Core 8 API  ──▶  SQL Server 2022
                      /            /api/*, /hubs/*          │
                      │                                     ├─ SignalR hubs: /hubs/chat, /hubs/tracking, /hubs/notifications
                      │                                     ├─ Local file storage (outside wwwroot, re-encoded images)
                      └─ static assets                      ├─ Gemini (optional, server-side only)
                                                            └─ Background retention jobs (GPS logs 7 d, chat sessions 30 d)
```

- **Backend layers**: `SmartFix.Domain` (entities, enums, `BookingStateMachine`, `PricingCalculator`) →
  `SmartFix.Application` (services, DTOs, FluentValidation validators, interfaces) →
  `SmartFix.Infrastructure` (EF Core, migrations, seeding, JWT, hashing, storage, ImageSharp, Gemini client,
  classifiers, payment providers) → `SmartFix.Api` (controllers, hubs, middleware, Program.cs).
- **Accounts**: three independent tables `CUSTOMERS`, `TECHNICIANS`, `ADMINS` (no shared `USERS` table) plus an
  `EMAIL_REGISTRY` table that guarantees global e-mail uniqueness across roles.
- **Auth**: 15-minute JWT access token in an `HttpOnly; SameSite=Strict` cookie (`Secure` on HTTPS), 7-day rotating
  refresh tokens (hashed at rest, reuse detection revokes the whole family), CSRF double-submit token on unsafe methods,
  account lockout after 5 failures for 15 minutes, generic authentication errors.
- **Real-time**: SignalR with cookie authentication; group membership is authorised per booking (object-level checks).
- **Frontend**: React Router v6 route trees per portal with role guards, TanStack Query for server state, Axios with
  credentials/CSRF/refresh interceptors, React Hook Form + Zod, i18next, MUI theme (teal `#0F4C5C`, accent `#E0A526`,
  8-px grid, Cairo/Inter fonts), `stylis-plugin-rtl` for RTL.

---

## Quick start with Docker Compose

Prerequisites: Docker Engine 24+ with the Compose plugin, ~4 GB RAM free (SQL Server needs 2 GB).

```bash
cp .env.example .env
# Edit .env: set MSSQL_SA_PASSWORD, JWT_SIGNING_KEY (>= 32 random chars), ADMIN_EMAIL/ADMIN_PASSWORD.
# For a demo you can also set ENABLE_DEMO_ACCOUNTS=true.
docker compose up --build
```

Then open **http://localhost:8080** (`WEB_PORT`). The API is also published on **http://localhost:5000** (`API_PORT`).
On first start the API applies migrations (`APPLY_MIGRATIONS_ON_STARTUP=true`), seeds reference data
(governorates, areas, categories, services, platform settings) and creates/updates the administrator from
`ADMIN_EMAIL` / `ADMIN_PASSWORD`.

> The Docker images and the compose file were written for this layout but **could not be executed in the authoring
> environment (no Docker daemon available)** — please report any issue you hit on first run. The API itself was
> verified in-process (see [Testing](#testing)).

Useful commands:

```bash
docker compose logs -f api                 # API logs (Serilog, JSON-friendly console)
docker compose exec api dotnet SmartFix.Api.dll create-admin --email ops@example.com   # extra admin (password prompted/ADMIN_PASSWORD)
docker compose down -v                     # stop and delete the database volume
```

---

## Running without Docker

### Backend (API)

Prerequisites: .NET SDK 8.0.4xx and a reachable SQL Server 2022 (local instance or the `sqlserver` service from compose).

```bash
cd backend
export DB_CONNECTION_STRING='Server=localhost,1433;Database=SmartFix;User Id=sa;Password=<sa-password>;Encrypt=True;TrustServerCertificate=True'
export JWT_SIGNING_KEY='<at least 32 random characters>'
export ADMIN_EMAIL=admin@example.com ADMIN_PASSWORD='<10+ chars>'
export ENABLE_DEMO_ACCOUNTS=true                 # optional demo customer + technicians
export ASPNETCORE_ENVIRONMENT=Development         # Swagger UI at http://localhost:5000/swagger
dotnet run --project src/SmartFix.Api --urls http://localhost:5000
```

CLI sub-commands (no web server is started): `-- migrate`, `-- seed`, `-- create-admin --email <email> [--password <pwd>]`.

**Evaluation mode without SQL Server.** For a quick look on a machine without SQL Server you can run the API against
a local SQLite file: `export DB_PROVIDER=Sqlite DB_CONNECTION_STRING='Data Source=smartfix.db'`. The schema is created
from the EF model (no migrations) and `rowversion` optimistic-concurrency checks are not enforced by SQLite — use this
for evaluation only, never for production.

### Frontend

Prerequisites: Node.js 20+.

```bash
cd frontend
npm install
cp .env.example .env            # defaults proxy /api and /hubs to http://localhost:5000
npm run dev                     # http://localhost:5173
```

`npm run build` produces the production bundle in `frontend/dist`; `frontend/nginx.conf` shows how to serve it.

---

## Demo accounts

Demo accounts are **only** created when `ENABLE_DEMO_ACCOUNTS=true` (never enable it in production). Passwords can be
changed with `DEMO_*_PASSWORD` variables; the defaults are:

| Role | E-mail | Password | Notes |
| --- | --- | --- | --- |
| Admin | value of `ADMIN_EMAIL` | value of `ADMIN_PASSWORD` | Always required (no default password is shipped). |
| Customer | `customer@smartfix.test` | `Customer-Pass-12345` | Cairo address, Arabic preferred. |
| Technician | `tech@smartfix.test` | `Technician-Pass-12345` | "Ahmed the Plumber" — already verified so he can be booked immediately. |

Additional technicians can be registered from `/register/technician`; they become bookable after an admin approves
their verification documents in *Admin → Technicians → Verification*.

Log in at `/login?role=Customer`, `/login?role=Technician` or `/login?role=Admin` (the login page also has a role selector).

---

## Usage walkthrough

1. **Customer** → *New request*: choose a service (unit and price shown), describe the problem, upload photos, pick
   governorate/area, drop the map pin, choose an appointment slot (15-minute Cairo-time slots, 08:00–23:00, up to 90 days
   ahead; past slots are disabled client-side using the server clock and rejected server-side with `INVALID_SCHEDULE`;
   open requests can be rescheduled with `PUT /requests/{id}/schedule`), quantity and urgency. The quote (base, urgent fee, total) is computed by the
   backend `PricingService` (`decimal(12,2)`, `MidpointRounding.AwayFromZero`).
2. The request page shows **AI analysis** (if a Gemini key is configured) and **suggested technicians**; the customer
   books one. Booking creation copies a financial snapshot (base, urgent fee, total, commission, payout) onto the booking.
3. **Technician** → *Jobs*: accept (max 3 active, checked at creation and acceptance with concurrency protection) →
   *On the way* (GPS sharing with consent; customer sees the pin and ETA) → *Arrived* → upload **before** photos →
   *Start* → upload **after** photos → *Complete*.
4. **Chat** is available from acceptance until the booking is closed, in real time over SignalR and persisted in `MESSAGES`.
5. **Payment** (two different money flows, both with a per-booking commission snapshot taken from `PLATFORM_SETTINGS`
   at booking time — later rate changes never alter existing bookings):
   - **Cash** (customer → technician): the assigned technician must press *Confirm cash received*
     (`POST /bookings/{id}/payment/cash-received`, idempotent) before the job can be completed. That creates exactly one
     `COMMISSION_DEBT` for the platform commission; the platform owes the technician nothing. A technician with
     outstanding commission cannot accept or receive new jobs (`COMMISSION_DEBT_OUTSTANDING`) until the debt is settled:
     he declares a transfer to the platform account (`POST /payments/commission/settlements`, reference + receipt →
     `PENDING_VERIFICATION`) and an admin verifies or rejects it (`POST /admin/settlements/{id}/verify|reject`). Partial
     settlements reduce the debt but only a fully settled debt unblocks the technician.
   - **Bank transfer / InstaPay** (customer → platform → technician): the customer submits the transfer reference and a
     proof (`AWAITING_VERIFICATION`); the technician cannot go *On the way* until an admin verifies it
     (`POST /admin/payments/{id}/verify` → `PAID`, `PAYMENT_NOT_VERIFIED` otherwise). Verification creates a held `PAYOUT`
     (`PENDING`), which becomes `AVAILABLE` when the service is completed and `PAID` when an admin records the manual
     transfer (`POST /admin/payouts/{id}/mark-paid` with method + reference).
6. **Review** (1–5 stars, once per booking, after completion) and **complaints** (with evidence) are available from the
   booking page; admins resolve complaints with refund / penalty / block + note.
7. **Admin** closes the booking (`CLOSED`) once it is completed, the payment is `PAID` and no complaint is open.

---

## API overview

Base URL `/api` (125 endpoints, Swagger UI at `/swagger` in Development only). Responses use stable error codes
(`{ code, message, details, correlationId }`) that the frontend translates. Unsafe methods require the `X-CSRF-Token`
header (value from the `XSRF-TOKEN` cookie, obtainable via `GET /api/auth/csrf`). Creation endpoints for bookings,
payments, reviews and complaints require an `Idempotency-Key` header.

| Area | Endpoints (abridged) |
| --- | --- |
| Auth (10) | `POST /auth/register/customer`, `POST /auth/register/technician`, `POST /auth/login`, `POST /auth/refresh`, `POST /auth/logout`, `GET /auth/me`, `GET /auth/csrf`, `POST /auth/forgot-password`, `POST /auth/reset-password`, `POST /auth/change-password` |
| Catalog (8) | `GET /catalog/categories`, `GET /catalog/services`, `GET /catalog/services/{id}`, `GET /catalog/services/{id}/quote` (price preview), `GET /catalog/pricing` (public pricing settings), `GET /catalog/schedule` (Cairo time, slot rules, next available slot), `GET /catalog/governorates`, `GET /catalog/governorates/{id}/areas` |
| Service requests (7) | `POST /requests` (multipart, ≤ 5 images), `GET /requests`, `GET /requests/{id}`, `GET /requests/{id}/suggestions`, `POST /requests/{id}/reanalyze`, `POST /requests/{id}/cancel`, `PUT /requests/{id}/schedule` (reschedule) |
| Bookings (19) | `GET|POST /bookings`, `GET /bookings/{id}`, `POST /bookings/{id}/accept|decline|cancel|status|close`, `POST /bookings/{id}/photos?type=BEFORE|AFTER`, `GET|POST /bookings/{id}/messages`, `POST /bookings/{id}/messages/read`, `POST /bookings/{id}/tracking-consent`, `POST /bookings/{id}/location`, `GET /bookings/{id}/tracking`, `POST /bookings/{id}/review`, `GET /bookings/{id}/payment`, `POST /bookings/{id}/payment/method`, `POST /bookings/{id}/payment/cash-received` (technician) |
| Payments (5) | `GET /payments/instructions` (platform accounts per method, `isConfigured`, `direction`), `POST /payments/{id}/proof` (multipart: proof + transferReference), `GET /payments/payouts/me`, `GET /payments/commission/me` (technician commission account), `POST /payments/commission/settlements` (multipart: amount, method, transferReference, receipt) |
| Technicians (11) | `GET|PUT /technicians/me`, `GET|PUT /technicians/me/payout-details` (own InstaPay / bank payout account, full values for the owner), `PUT /technicians/me/skills|areas|availability`, `POST /technicians/me/photo`, `POST /technicians/me/verification-documents`, `GET /technicians/me/dashboard`, `GET /technicians/{id}/reviews` (customer or technician) |
| Customers (7) | `GET|PUT /customers/me`, `GET /customers/me/dashboard`, `GET /customers/me/favorites`, `PUT|DELETE /customers/me/favorites/{technicianId}`, `GET /technicians/{id}/public` |
| Complaints / Notifications / Community / Chat (15) | `POST /complaints` (multipart), `GET /complaints` (role-aware: customer → own, technician → about them), `GET /complaints/{id}` (with `responses[]`), `POST /complaints/{id}/responses` (`{content}` 5–2000 chars; customer, technician or admin; rejected once RESOLVED); `GET /notifications`, `POST /notifications/{id}/read`, `POST /notifications/read-all`; `GET|POST /community/posts`, `GET /community/posts/{id}`, `POST /community/posts/{id}/comments`; `POST /chat/sessions`, `GET /chat/sessions/{id}`, `POST /chat/sessions/{id}/language`, `POST /chat/sessions/{id}/messages` |
| Files (2) | `GET /files/{kind}/{id}` (authorised per object: `request-images`, `work-photos`, `payment-proofs`, `verification-docs`, `complaint-evidence`), `GET /files/technicians/{id}/photo` |
| Admin (42) | `GET /admin/dashboard`; technicians (`GET`, `GET {id}`, `GET {id}/profile`, `GET {id}/payouts`, `GET {id}/payout-details` (full destination, audited), `approve`, `reject`, `block`, `unblock`, `DELETE` with `{reason}`); customers (`GET`, `block`, `unblock`, `DELETE`); `GET /admin/bookings/{id}/locations`; payments (`GET`, `GET {id}`, `verify`, `reject`); payouts (`GET` with masked `destination` per row, `GET {id}` → `{payout, technicianPayoutDetails, snapshot}`, `mark-paid` with method + reference + optional admin-entered `destination`; 422 `PAYOUT_DESTINATION_MISSING` when the technician has no account for that method); settlements (`GET /admin/settlements`, `verify`, `reject`); commission (`GET /admin/commission/debtors`, `GET /admin/technicians/{id}/commission`); complaints (`GET {id}`, `status`, `resolve`); catalog (`GET /admin/catalog`, categories & services `POST|PUT|DELETE`); community moderation (`POST …/moderate?status=Visible|Hidden|Deleted`); `GET|PUT /admin/settings`; `GET /admin/audit-logs` |

SignalR hubs (cookie-authenticated): `/hubs/chat` (`JoinBooking`, `SendMessage`, `MarkRead` → `ReceiveMessage`),
`/hubs/tracking` (`JoinTracking`, `UpdateLocation` → `LocationUpdated`, `TrackingStateChanged`),
`/hubs/notifications` (`NotificationReceived`, `BookingUpdated`).

---

## Configuration reference

All settings are in `backend/src/SmartFix.Api/appsettings.json` and can be overridden with environment variables
(`Section__Key` form or the friendly aliases below, mapped in `EnvironmentAliases.cs`). `.env.example` documents every
variable used by Docker Compose.

| Variable | Purpose |
| --- | --- |
| `DB_CONNECTION_STRING`, `DB_PROVIDER` | SQL Server connection (default provider) or `Sqlite` for evaluation. |
| `APPLY_MIGRATIONS_ON_STARTUP`, `SEED_ON_STARTUP` | Automatic migration / seeding at start-up. |
| `JWT_SIGNING_KEY`, `JWT_ISSUER`, `JWT_AUDIENCE` | Access-token signing (HS256, key ≥ 32 chars). |
| `PUBLIC_BASE_URL` | Single allowed CORS origin and base for password-reset links. |
| `FORCE_SECURE_COOKIES` | Force the `Secure` cookie flag behind a TLS-terminating proxy. |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD`, `ADMIN_FULL_NAME` | First administrator (created/updated at start-up). |
| `ENABLE_DEMO_ACCOUNTS`, `DEMO_*` | Demo customer/technicians (development only). |
| `PLATFORM_BANK_*`, `PLATFORM_INSTAPAY_*` | Optional initial platform account details; normally entered in Admin → Settings (persisted in `PLATFORM_SETTINGS`, audited, masked in audit logs). Methods stay "not configured" (and cannot be selected) until the details exist. |
| `GEMINI_API_KEY`, `GEMINI_MODEL`, `GEMINI_THINKING_LEVEL` | Assistant + AI request analysis. Default model `gemini-3.5-flash-lite` (stable Flash-Lite generation, thinking level `minimal`). The key is read by the backend only; without it the assistant answers with a clearly marked fallback (`assistantStatus: FALLBACK`, `fallbackReason: ASSISTANT_NOT_CONFIGURED`). Diagnose with `dotnet run --project src/SmartFix.Api -- check-gemini` or the admin **Support assistant** card in Settings. |
| `CLASSIFIER_PROVIDER`, `ML_SERVICE_URL` | `None` / `Llm` (default) / `Ml` (external `POST /predict`, see `ml-model/README.md`). |
| `STORAGE_ROOT`, `LOG_DIRECTORY` | Upload storage (outside wwwroot) and Serilog file sink. |
| `RateLimiting__AuthPerMinute` … | Rate-limit policies (auth 10, chat 10, upload 30, tracking 60, global 300 per minute). |
| `Seed__CommissionRate`, `Seed__UrgentSurchargeRate`, `Seed__MaxActiveBookingsPerTechnician`, `Seed__EtaAverageSpeedKmh`, `Seed__MaxQuantity` | Initial values written to `PLATFORM_SETTINGS` on first seed (0.10, 0.10, 3, 30 km/h, 1000); afterwards admins edit them in *Admin → Settings*. |

---

## Testing

| Suite | Command | Last verified result |
| --- | --- | --- |
| Backend unit tests (pricing, booking/payment state machines, commission ledger & rounding, Cairo scheduling rules, password policy, photo rules, reviews, limits, file validation, idempotency, Gemini client request/response/error classification, assistant fallback & history) | `cd backend && dotnet test SmartFix.sln -c Release` | 170 / 170 passed |
| Backend integration tests (auth, authz/IDOR, CSRF, idempotency, cash + electronic payment flows, debt gate, settlements, settings persistence, scheduling, registration transactions, payout account privacy/validation/snapshot, complaint response thread, migration inspection) | included in the command above | 46 passed / 1 skipped (the skipped test runs the real migrations only when `SMARTFIX_TEST_SQLSERVER` points at a SQL Server) |
| Frontend type-check | `cd frontend && npx tsc --noEmit` | 0 errors |
| Frontend unit tests (auth forms, password policy UI, guards, request form + appointment picker, payment section, admin settings form + assistant status card, support chat widget fallback display, payout account card + IBAN/InstaPay rules, complaint thread, language switcher/i18n/RTL, logo) | `cd frontend && npm test` | 57 / 57 passed (15 files) |
| Frontend production build | `cd frontend && npm run build` | OK |
| Live API workflow script (281 checks: registration → verification → scheduling rules & reschedule → request → booking lifecycle → tracking → photos → cash receipt → commission debt gate → settlements (partial / reject / full) → platform account settings → bank-transfer verification gate → held/available/paid payouts → commission snapshot → close → reviews → limits → favourites → dashboards → admin catalog/audit → community & moderation → assistant → notifications → complaints → block/unblock → password change → logout) | `python3 backend/tests/e2e/api_smoke.py --base http://localhost:5000` against a running API | 281 / 281 passed (SQLite evaluation mode) |
| Live SignalR script (23 checks: anonymous rejection, real-time chat fan-out, booking-room authorisation, GPS updates, validation, notifications) | `node backend/tests/e2e/signalr_smoke.mjs --base http://localhost:5000` (needs `frontend/node_modules`) | 23 / 23 passed |

Both live scripts expect demo accounts to be enabled and relaxed rate limits (e.g. `RateLimiting__AuthPerMinute=1000`),
otherwise the login burst trips the auth limiter by design.

**Not verified in the authoring environment:** running against a real SQL Server instance (no SQL Server / Docker
available — the migration script `schema.sql` was generated by EF Core, and the model is exercised through the SQLite
provider), the Docker images and nginx configuration, and manual browser testing of the UI (no browser available;
behaviour is covered by Vitest component tests and the API-level scripts).

---

## Security

- OWASP-oriented defaults: `Content-Security-Policy` (`default-src 'self'`, OSM tiles for images, `frame-ancestors 'none'`),
  `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy: geolocation=(self)`,
  HSTS on HTTPS, `Cache-Control: no-store` on API responses, single-origin CORS.
- Tokens never reach JavaScript or `localStorage`: HttpOnly cookies + CSRF double-submit for every unsafe request.
- Refresh tokens are hashed, rotated on every use, with reuse detection and family revocation; password-reset tokens are
  hashed, single-use and expire after 30 minutes; passwords must have ≥ 10 characters with upper-case, lower-case, digit
  and special characters (`PasswordPolicy` in the Domain layer, enforced for registration, admin creation/seeding, reset
  and change; existing accounts keep working) and are hashed with PBKDF2-SHA256.
- Blocked and soft-deleted accounts are rejected on every request by `AccountStatusMiddleware` (and on hub connections);
  admin block/delete actions invalidate the short status cache immediately.
- Object-level authorisation on every booking/request/file/payment endpoint (IDOR tests included).
- Uploads: size limits (5 MB images / 10 MB documents), magic-byte checks, images re-encoded with ImageSharp (EXIF
  stripped), GUID file names, storage outside `wwwroot`, served through an authorised endpoint only.
- Rate limiting per policy (auth, chat, uploads, tracking, global); account lockout; generic auth errors.
- Audit log for sensitive admin/user actions without secrets or national IDs; PII masked in logs.
- Secrets only via environment/user-secrets; the Gemini key is used server-side only.
- Dependency note: `SixLabors.ImageSharp` is pinned to 3.1.12 (last version under the Apache-2.0 licence). Advisories
  published for 3.1.x affect TIFF encoding/decoding and ICC/histogram code paths that SmartFix does not use (uploads are
  restricted to JPEG/PNG/WebP — plus PDF for documents — and re-encoded; TIFF is rejected by the magic-byte check). Upgrading to 3.2+/4.x requires a
  Six Labors licence (free for OSS/small business) — see `backend/README.md`.

---

## Design decisions

- **Three account tables** instead of a polymorphic user table: simpler per-role schema, no accidental privilege mixing;
  `EMAIL_REGISTRY` keeps e-mail uniqueness global. The JWT carries `role` + account id and every controller is
  role-scoped (shared endpoints live in dedicated controllers, e.g. `TechnicianReviewsController`).
- **State machine in the Domain layer** (`BookingStateMachine`) is the single source of truth for transitions, actor
  roles and prerequisites (photos, payment, complaints); controllers only call it.
- **Pricing** is computed once by `PricingService` and snapshotted onto the booking (`base`, `urgent_fee`, `total`,
  `commission`, `payout`), so later changes to catalogue prices or commission never alter existing bookings.
- **Payments are manual by design** (cash / bank transfer / InstaPay). `IPaymentProvider` + `ManualPaymentProvider`
  isolate the flow; `GatewayPaymentProviderStub` documents how an online gateway would plug in (it throws
  `NotSupportedException` — nothing is simulated). `PaymentStateMachine` (payment statuses `PENDING_PAYMENT →
  AWAITING_VERIFICATION → PAID | REJECTED`), `CommissionLedger` (debt allocation, `decimal(12,2)` rounding) and the
  `COMMISSION_DEBTS` / `COMMISSION_SETTLEMENTS` / `COMMISSION_SETTLEMENT_ALLOCATIONS` tables keep every amount
  traceable; nothing is ever marked paid without a technician cash confirmation or an admin verification.
- **Branding**: original SVG logo set in `frontend/public/brand/` (`smartfix-logo-horizontal.svg`,
  `smartfix-logo-horizontal-dark.svg`, `smartfix-mark.svg`, `smartfix-mark-outline.svg`) plus `frontend/public/favicon.svg`;
  rendered in React by `AppLogo` / `LogoMark` (`frontend/src/components/AppLogo.tsx`).
- **Technician suggestions** are a transparent score (area match, availability slot, rating, review count, free
  capacity, favourite bonus) over real data — no fake ranking.
- **GPS**: positions come only from the technician's browser (`watchPosition`) with consent; the server validates ranges,
  throttles, stores `LOCATION_LOGS`, computes Haversine distance and an ETA labelled as an estimate (average speed from `PLATFORM_SETTINGS`).
- **Assistant**: plain support chat on `gemini-3.5-flash-lite` (REST `generateContent`, no SDK); language chosen first; Gemini key server-side only;
  classification JSON is validated against the catalogue; every failure (missing/invalid key, model not found, permission, quota, rate limit,
  timeout, network, empty/unexpected response) is classified into a stable `ASSISTANT_*` code, logged without secrets and shown to the user
  as an explicit fallback that never claims the message was processed; transient failures are retried with exponential backoff.
- **Soft deletes** everywhere user data is involved; catalogue deletions deactivate rather than remove rows.
- **SQLite evaluation mode** exists only to make the API runnable without SQL Server; production uses SQL Server with
  `rowversion` concurrency on bookings and payments.

---

## Troubleshooting

| Symptom | Cause / fix |
| --- | --- |
| `Jwt:SigningKey (env JWT_SIGNING_KEY / Jwt__SigningKey) must be set …` at start-up | Set `JWT_SIGNING_KEY` to a random string of at least 32 characters. |
| Cannot log in as admin | No admin is shipped: set `ADMIN_EMAIL` + `ADMIN_PASSWORD` before the first start or run `-- create-admin --email <email>`. |
| `429 Too Many Requests` during scripted logins | Auth rate limit is 10/min per IP by design; raise `RateLimiting__AuthPerMinute` for load/e2e scripts. |
| `403 CSRF_VALIDATION_FAILED` | Send `X-CSRF-Token` matching the `XSRF-TOKEN` cookie; the token is rotated at login — read the cookie again after logging in. |
| `415 Unsupported Media Type` on `DELETE /api/admin/technicians/{id}` | The endpoint requires a JSON body `{ "reason": "..." }`. |
| Cookies not stored by the browser | Behind a TLS-terminating proxy make sure `X-Forwarded-Proto` is forwarded (nginx config does) or set `FORCE_SECURE_COOKIES=true`; the SPA and API must share one origin (nginx) or `PUBLIC_BASE_URL` must be the SPA origin. |
| Map tiles missing | The CSP (`SecurityHeadersMiddleware`) allows `https://*.tile.openstreetmap.org` only; for another tile server change `VITE_MAP_TILE_URL` and the `img-src` directive, and respect the tile usage policy. |
| Assistant says it is unavailable | Open **Admin → Settings → Support assistant** (or run `dotnet run --project src/SmartFix.Api -- check-gemini`): `ASSISTANT_NOT_CONFIGURED` = no key, `ASSISTANT_INVALID_KEY` = wrong key, `ASSISTANT_MODEL_NOT_FOUND` = bad `GEMINI_MODEL`, `ASSISTANT_QUOTA_EXCEEDED`/`ASSISTANT_RATE_LIMITED` = Google quota, `ASSISTANT_NETWORK_ERROR`/`ASSISTANT_TIMEOUT` = connectivity. Details in the API log (`Gemini … request failed`). |
| SQL Server container unhealthy | Password policy (8+ chars, upper/lower/digit/symbol) or not enough RAM (2 GB minimum). |
| `dotnet ef` errors about `obj` paths | Build outputs live in `.smartfix-build/` (or `$SMARTFIX_BUILD_ROOT`), pass `--msbuildprojectextensionspath` as described in `backend/README.md`. |

---

## What is intentionally not implemented

- **Machine-learning classifier**: only the integration contract (`ml-model/README.md`, `IServiceClassifier`,
  `Classifier:Provider=Ml` adapter). No model, dataset or training code is included, and nothing pretends to be one.
- **Online payment gateway**: documented stub only; all real flows are manual payments with admin confirmation.
- **E-mail/SMS delivery**: password-reset links are written to the log (`IEmailSender` → `LoggingEmailSender`) so the
  flow is testable without an SMTP provider; plug in a real sender via DI.

---

## License

Copyright © 2026 SmartFix. All rights reserved — license to be decided by the project owner (Antonios Reda).
