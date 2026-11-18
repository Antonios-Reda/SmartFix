# SmartFix frontend (React 18 + TypeScript + Vite)

Single-page application with three portals (`/customer/*`, `/technician/*`, `/admin/*`), Arabic (RTL, default)
and English (LTR), light/dark themes and real-time features over SignalR.

## Stack

React 18, TypeScript, Vite 5, MUI 6 (custom theme: teal `#0F4C5C`, accent `#E0A526`, 8 px grid, Cairo/Inter
fonts, RTL through `stylis-plugin-rtl`), React Router 6, TanStack Query 5, Axios (cookie credentials, CSRF
header, 401 → refresh-once interceptor), React Hook Form + Zod, i18next (`src/i18n/locales/{ar,en}/common.json`),
Leaflet / react-leaflet (OpenStreetMap tiles), `@microsoft/signalr`, notistack, Vitest + Testing Library.

## Scripts

```bash
npm install
npm run dev          # http://localhost:5173 — proxies /api and /hubs to VITE_DEV_API_PROXY (default http://localhost:5000)
npm run lint         # tsc --noEmit
npm test             # vitest run (jsdom)
npm run build        # tsc + vite build → dist/
npm run generate:types   # regenerate src/api/types.ts from a running API's Swagger document
```

## Configuration (`.env`, see `.env.example`)

| Variable | Meaning |
|----------|---------|
| `VITE_API_BASE_URL` | API origin. Leave empty for same-origin / proxied set-ups (recommended; cookies stay first-party). |
| `VITE_DEV_API_PROXY` | Backend address used by the Vite dev-server proxy. |
| `VITE_MAP_TILE_URL` | Leaflet tile URL template (OpenStreetMap by default — respect the tile usage policy). |

No tokens are stored in `localStorage`; only the theme (`smartfix.theme`) and language (`smartfix.language`).

## Structure

```
src/
  app/            router, providers (theme + RTL cache, query client, snackbar, auth), theme
  api/            axios client (CSRF + refresh), typed endpoint wrappers, error helpers, generated OpenAPI types
  auth/           AuthContext (cookie session, /api/auth/me), route guards (RequireRole, RedirectIfAuthenticated)
  i18n/           i18next setup, Intl formatters (EGP / dates), locale JSON (ar, en)
  hooks/          useCooldownAction (5 s lock + countdown on critical buttons), useSignalR, useLocationSharing, …
  components/     shared UI (FilePicker with client-side validation, StatusChip, ProtectedImage, map, chat, …)
  layouts/        public, customer, technician and admin shells
  pages/          public (landing, login, register, password reset), customer, technician, admin, shared booking views
  test/           Vitest setup and render helpers
```

## Tests

`npm test` runs the Vitest suites: login form validation + role selection, route guards, new-request form
schema/steps/live quote, cooldown hook/button, file picker (size/type/count rejection), payment section
(proof upload, cash confirmation rules), i18n key parity, currency formatting and RTL switching.

## Docker

`Dockerfile` builds the SPA and serves it with nginx (`nginx.conf`), proxying `/api`, `/hubs` and `/health`
to the API container so cookies remain first-party. See the root `docker-compose.yml`.
