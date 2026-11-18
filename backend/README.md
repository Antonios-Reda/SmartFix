# SmartFix backend (ASP.NET Core 8 Web API)

Clean Architecture solution — `SmartFix.sln`:

| Project | Responsibility |
|---------|----------------|
| `src/SmartFix.Domain` | Entities, enums, domain exceptions and pure domain services: `PricingCalculator`, `BookingStateMachine`, `PaymentStateMachine`, `GeoMath` (Haversine/ETA). No dependencies. |
| `src/SmartFix.Application` | Use cases (`Services/*`), DTOs, FluentValidation validators, option classes, interfaces for infrastructure (`IAppDbContext`, `IFileStorage`, `IServiceClassifier`, `IGeminiClient`, `IPaymentProvider`, …). |
| `src/SmartFix.Infrastructure` | EF Core 8 `AppDbContext` + migrations, seeding, JWT/password hashing, local file storage + ImageSharp upload processing, Gemini client, classifiers (`None`/`Llm`/`Ml`), `ManualPaymentProvider`, retention background service. |
| `src/SmartFix.Api` | Controllers, SignalR hubs (`/hubs/chat`, `/hubs/tracking`, `/hubs/notifications`), middleware (security headers, exception envelope, account status, CSRF), rate limiting, Serilog, Swagger (Development only), CLI commands. |
| `tests/SmartFix.UnitTests` | xUnit tests for pricing, booking/payment state machines, commission ledger (1000 / 10 % → 100 / 900, rounding, allocation), Cairo scheduling rules, password policy, photo rules, file validation, GeoMath, idempotency helpers (80 tests). |
| `tests/SmartFix.IntegrationTests` | `WebApplicationFactory` tests on SQLite in-memory covering auth, authz/IDOR, bookings, cash + electronic payment flows, debt gate, settlements, platform settings, scheduling, reviews, limits, uploads, idempotency, transactional registration and migration inspection (38 tests: 37 run, 1 skipped unless `SMARTFIX_TEST_SQLSERVER` is set). The host uses a retrying execution strategy so SQL Server's "user-initiated transactions" rule is enforced on SQLite too. |

Build outputs (`bin/`, `obj/`) are redirected **outside the repository** by `Directory.Build.props`
(`SMARTFIX_BUILD_ROOT`, default `../.smartfix-build/` next to the repo).

## Prerequisites

* .NET SDK 8.0 (`global.json` rolls forward to the latest 8.0 feature band).
* SQL Server 2022 (Docker: `mcr.microsoft.com/mssql/server:2022-latest`) — or `DB_PROVIDER=Sqlite` for a quick local evaluation.
* Optional: `dotnet tool install --global dotnet-ef --version 8.*` for migrations.

## Configuration

All settings live in `src/SmartFix.Api/appsettings*.json` and can be overridden with environment
variables (`Section__Key`) or the friendly aliases in `Infrastructure/EnvironmentAliases.cs`
(`DB_CONNECTION_STRING`, `JWT_SIGNING_KEY`, `FRONTEND_ORIGIN`, `STORAGE_ROOT`, `GEMINI_API_KEY`,
`ADMIN_EMAIL`, `ADMIN_PASSWORD`, `ENABLE_DEMO_ACCOUNTS`, …). See the root `.env.example` for the full list.

Required at start-up: `ConnectionStrings:Default` and `Jwt:SigningKey` (≥ 32 characters). Everything else has safe defaults.

## Run locally

```bash
cd backend
export DB_CONNECTION_STRING='Server=localhost,1433;Database=SmartFix;User Id=sa;Password=<sa password>;Encrypt=True;TrustServerCertificate=True'
export JWT_SIGNING_KEY='<random string, at least 32 characters>'
export ADMIN_EMAIL=admin@example.com ADMIN_PASSWORD='<at least 10 characters>'
export ASPNETCORE_ENVIRONMENT=Development            # Swagger at /swagger, migrations + seed on start-up
dotnet run --project src/SmartFix.Api --urls http://localhost:5000
```

`appsettings.Development.json` sets `Database:ApplyMigrationsOnStartup=true` and `SeedOnStartup=true`;
in Production apply migrations explicitly (`dotnet run --project src/SmartFix.Api -- migrate`) or set
`APPLY_MIGRATIONS_ON_STARTUP=true`.

### Evaluation mode without SQL Server

```bash
export DB_PROVIDER=Sqlite DB_CONNECTION_STRING='Data Source=/tmp/smartfix.db' APPLY_MIGRATIONS_ON_STARTUP=true
```

The schema is created from the EF model (`EnsureCreated`), migrations are not used, decimals are stored as
REAL and `rowversion` optimistic concurrency is not enforced. Use SQL Server for anything beyond a demo.

### CLI commands (no web server is started)

```bash
dotnet run --project src/SmartFix.Api -- migrate                      # apply pending migrations
dotnet run --project src/SmartFix.Api -- seed                         # upsert reference data (+ configured accounts)
dotnet run --project src/SmartFix.Api -- create-admin --email a@b.c   # password from --password, ADMIN_PASSWORD or stdin
dotnet run --project src/SmartFix.Api -- check-gemini                 # assistant diagnostics: exit 0 = Gemini answered, 1 = failed (reason printed), 3 = no key (fallback mode)
```

### Migrations

```bash
dotnet ef migrations add <Name> --project src/SmartFix.Infrastructure --startup-project src/SmartFix.Infrastructure
dotnet ef migrations script --idempotent -o ../schema.sql --project src/SmartFix.Infrastructure --startup-project src/SmartFix.Infrastructure
```

(`DesignTimeDbContextFactory` uses `DB_CONNECTION_STRING` when present; no database is needed to generate scripts.)

Migration chain: `20261109131336_InitialCreate` (original 36-table schema) → `20261114201638_PaymentRedesign`
(non-destructive: adds `COMMISSION_DEBTS`, `COMMISSION_SETTLEMENTS`, `COMMISSION_SETTLEMENT_ALLOCATIONS`,
`PAYMENTS.CashReceivedAt/CashReceivedByTechnicianId`, `PAYOUTS.AvailableAt/Method/RowVersion`, new CHECK constraints, and a
legacy data mapping: `PROOF_SUBMITTED → AWAITING_VERIFICATION`, `CONFIRMED → PAID`, `CASH_CONFIRMED_BY_CUSTOMER →
PENDING_PAYMENT` — uncertain cash history is never classified as paid; `Down()` reverses it). SQLite evaluation mode
creates the schema from the model (`EnsureCreated`) because the migration SQL is SQL Server specific.

## Tests

```bash
dotnet test SmartFix.sln -c Release
```

Integration tests run the real pipeline (middleware, controllers, validators, services) against SQLite
in-memory; `rowversion` conflicts and SQL Server-specific behaviour are covered by unit tests of the
domain services and must be re-verified against SQL Server in staging.

## API overview

Every response error uses the envelope `{ code, message, details[], correlationId }` with stable codes
(`VALIDATION_FAILED`, `INVALID_CREDENTIALS`, `ACCOUNT_LOCKED`, `ACCOUNT_BLOCKED`, `FORBIDDEN`, `NOT_FOUND`,
`INVALID_TRANSITION`, `PHOTOS_REQUIRED`, `MAX_ACTIVE_BOOKINGS_REACHED`, `IDEMPOTENCY_KEY_REQUIRED`,
`IDEMPOTENCY_KEY_REUSED`, `CONCURRENCY_CONFLICT`, `RATE_LIMITED`, …) that the frontend translates.

| Area | Endpoints |
|------|-----------|
| Auth | `GET /api/auth/csrf`, `POST /api/auth/register/customer`, `POST /api/auth/register/technician`, `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout`, `GET /api/auth/me`, `POST /api/auth/forgot-password`, `POST /api/auth/reset-password`, `POST /api/auth/change-password` |
| Catalog | `GET /api/catalog/categories`, `/services`, `/services/{id}`, `/services/{id}/quote`, `/governorates`, `/governorates/{id}/areas`, `/pricing` |
| Requests | `POST /api/requests` (multipart, ≤ 5 images, `Idempotency-Key`), `GET /api/requests`, `GET /api/requests/{id}`, `POST /api/requests/{id}/cancel`, `POST /api/requests/{id}/reanalyze`, `GET /api/requests/{id}/suggestions` |
| Bookings | `GET/POST /api/bookings`, `GET /api/bookings/{id}`, `/accept`, `/decline`, `/cancel`, `/status`, `/close` (admin), `/photos` (BEFORE/AFTER), `/tracking-consent`, `GET /tracking`, `POST /location`, `GET/POST /messages`, `/messages/read`, `POST /review`, `GET /payment`, `POST /payment/method` |
| Payments | `POST /api/payments/{id}/proof` (multipart), `POST /api/payments/{id}/confirm-cash`, `GET /api/payments/payouts/me` |
| Complaints | `POST /api/complaints` (multipart evidence), `GET /api/complaints`, `GET /api/complaints/{id}` |
| Customers | `GET/PUT /api/customers/me`, `/dashboard`, `/favorites`, `PUT|DELETE /favorites/{technicianId}`, `GET /api/technicians/{id}/public` |
| Technicians | `GET/PUT /api/technicians/me`, `/skills`, `/areas`, `/availability`, `POST /photo`, `POST /verification-documents`, `/dashboard`, `GET /api/technicians/{id}/reviews` |
| Community | `GET/POST /api/community/posts`, `GET /api/community/posts/{id}`, `POST /api/community/posts/{id}/comments` |
| Chat (assistant) | `POST /api/chat/sessions`, `GET /api/chat/sessions/{id}`, `POST /api/chat/sessions/{id}/language`, `POST /api/chat/sessions/{id}/messages` (reply carries `assistantStatus` `OK`/`FALLBACK` + `fallbackReason`); admin diagnostics `GET /api/admin/assistant/status`, `POST /api/admin/assistant/probe` (never return the key) |
| Notifications | `GET /api/notifications`, `POST /api/notifications/{id}/read`, `POST /api/notifications/read-all` |
| Files | `GET /api/files/{kind}/{id}` (object-level authorization on every file), `GET /api/files/technicians/{id}/photo` |
| Admin | `/api/admin/dashboard`, `/technicians…` (approve/reject/block/unblock/delete), `/customers…`, `/payments…` (confirm/reject), `/payouts…` (mark-paid), `/complaints…` (status/resolve), `/catalog…`, `/settings`, `/audit-logs`, `/community/*/moderate`, `/bookings/{id}/locations` |

Swagger UI (`/swagger`) is available only when `ASPNETCORE_ENVIRONMENT=Development`.

## Security notes

* Access token: 15-minute JWT in `sf_access` (HttpOnly, SameSite=Strict, Secure when HTTPS or `FORCE_SECURE_COOKIES=true`).
  Refresh token: 7-day random token, hashed at rest, rotated on every refresh, family revocation on reuse (`TOKEN_REUSE_DETECTED`), cookie path `/api/auth`.
* CSRF: double-submit cookie `XSRF-TOKEN` + header `X-CSRF-Token` on every unsafe method (SignalR negotiates use the cookie session).
* Three independent account tables + `EMAIL_REGISTRY` for global email uniqueness; admins only via CLI or `ADMIN_EMAIL`/`ADMIN_PASSWORD`.
* Lockout 15 minutes after 5 failed logins, generic auth errors, password reset tokens hashed / 30 minutes / single use.
* `AccountStatusMiddleware` re-checks blocked/soft-deleted accounts on every authenticated request.
* Uploads: magic-byte sniffing, ImageSharp re-encode (EXIF stripped, max 2048 px), GUID file names, storage outside `wwwroot`, 5 MB images / 10 MB documents, served only through `/api/files` after authorization.
* Rate limiting (per minute): global 300, auth 10 per IP, chat 10, uploads 30, tracking 60.
* OWASP headers: CSP (`default-src 'self'` + OSM tiles), `nosniff`, `frame-ancestors 'none'`, Referrer-Policy, Permissions-Policy, HSTS over HTTPS.
* Audit logs never contain secrets or national IDs; PII is masked in application logs.
