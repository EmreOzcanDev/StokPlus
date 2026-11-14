# Progress Log

## 2026-07-23 — Phase 6 code complete (Reports & Performance)
- tools/StokPlus.SeedTool: Bogus seeder, 120k orders × 8-12 lines (~1.1M items), 365-day spread, 5 categories / 50 products / 3 warehouses / 200 customers; aborts if orders exist
- k6/sales-report.js: two 50s @ 5 VU ramps (baseline then optimized), thresholds baseline p95 < 5s / optimized p95 < 1s
- docs/performance.md: endpoints, optimization explanation, seed + k6 instructions, results table pending
- Baseline/optimized handlers + indexes already existed from Phase 1 (verified in StokDbContext.cs + InitialCreate migration)
- Verify: dotnet build clean; dotnet test 59/59
- Open: k6 run + results (needs Docker/SQL Server)


## 2026-07-23 — Phase 5 complete (Admin Panel)
- web/stokplus-admin: Vite + React 19 + TS; TanStack Query, react-router-dom, RHF + Zod, Recharts, vitest + Testing Library
- Pages: Login (RHF+Zod), Dashboard (sales stats + per-product Recharts bar), Catalog (products/categories + create form), Stock (levels + movements + adjust), Orders (list + reserve/ship/complete/cancel actions), Users (admin-only role editor)
- Role-aware UI: Staff sees read-only (forms hidden), Users nav item Admin-only, page guard + API gate
- New backend: src/StokPlus.Api/Controllers/UsersController.cs — GET /api/users, PATCH /api/users/{id}/role; Program.cs gate: /api/users → rank 3 (Admin)
- New tests: tests/StokPlus.IntegrationTests/Users/UsersTests.cs — 5 tests (staff/manager 403, admin list, role update + staff denied, 404 unknown)
- Verify: `npm run build` clean; `npm test` 4/4; `dotnet test` 59/59
- Open: `npm run dev` smoke-check (needs live API + browser)


## 2026-07-23 — Phase 4 complete (Orders)
- Wrote tests/StokPlus.IntegrationTests/Orders/OrderTests.cs — 10 tests:
  - CreateOrder_Pending_WithCalculatedTotal (4 x 12.50 = 50)
  - Reserve_DebitsStockAndRecordsMovement
  - Reserve_InsufficientStock_Returns409
  - Ship_FromPending_Returns409
  - ReserveThenShip_SetsShippedAt
  - Complete_FromShipped
  - Cancel_Reserve_RestoresStockWithReleaseMovement
  - Cancel_Completed_Returns409
  - GetOrders_FiltersByCustomerAndPaginates
  - GetOrder_Unknown_Returns404
- Root cause of initial 404s: fixture seeded role `Staff`; the authorization architecture (role-rank gate in Program.cs) requires Manager+ for order/catalog/stock endpoints → all setup calls 403, then KeyNotFound-mapped 404 on order create. Fixed by seeding `Admin` in fixture (no auth architecture change).
- Full suite: 54/54 passed (13 unit + 41 integration).
- task_plan.md updated: Phase 4 complete, next = Phase 5 (Admin Panel).

## 2026-07-23 — Phase 3 complete
- Catalog (10) + Stock (9) integration tests green; committed bd9fe2f.
