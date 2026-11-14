# Progress Log

## 2026-07-23 — Phase 9 complete (Polish) — ALL 9 PHASES DONE
- README.md: mermaid architecture diagram, repository layout, local quick-start (docker-compose → dotnet run → Vite), API surface table, testing + coverage commands, performance + CI/CD pointers
- Per-role demo credentials table: admin/`Admin123!` (full), manager/`Manager123!` (writes + reports), staff/`Staff123!` (read-only) — matches DbSeeder
- .gitignore: added `*.log`; removed stray build-full.log
- Verify: `dotnet test` 129/129 (83 unit + 46 integration) ✅; `git status` clean ✅
- Open (need Docker/Azure): k6 performance run + results table (Phase 6), Testcontainers (Phase 7), first pipeline run → live demo link + screenshots (Phases 8/9)


## 2026-07-23 — Phase 8 code complete (CI/CD & Azure)
- deploy/Dockerfile.api — multi-stage .NET 8 (sdk:8.0 build → aspnet:8.0 runtime, non-root `appuser`, port 8080, `UseAppHost=false`)
- deploy/Dockerfile.admin — node:20 `npm ci` + `npm run build` → nginx:alpine serving dist/
- .dockerignore — excludes .git, bin/obj, dist, node_modules, tests/coverage, planning files
- azure-pipelines.yml — Build stage (Test: dotnet 8 restore/build + unit & integration tests with 80% coverlet gate `ExcludeByFile="**/Migrations/**"` + PublishCoberturaCoverage failIfCoverageIsLower:80 → Images: build/push stokplus/api + stokplus/admin to ACR tags buildnumber+latest → Migrate: dotnet-ef 8.0.11 `database update` against Azure SQL) + Deploy stage (AzureWebAppDeployment@v1 container deploy for both apps, app settings from Key Vault variable group, `curl /health` smoke)
- Verify: YAML parses (2 stages, 3+1 jobs) ✅; end-to-end pipeline run deferred (no Azure subscription / Docker here)
- Open: provision Azure (SQL, ACR, App Services, Key Vault, variable group `stokplus-azure`) + first pipeline run


## 2026-07-23 — Phase 7 complete (Test Hardening, coverage 80%+)
- tests/StokPlus.UnitTests/Infrastructure/InfrastructureTests.cs: DbSeederTests (empty-DB seed + idempotency), DesignTimeDbContextFactoryTests, AddInfrastructureTests (singleton registrations incl. AppDbContext, JwtTokenService, IPasswordHasher), PasswordHasherTests (hash/verify/reject + 25-char max) — removed old standalone PasswordHasherTests.cs (duplicate class)
- Production bug found + fixed: DbSeeder.SeedAsync crashed on an empty DB (store query before SaveChanges; supplier.Id=0 as FK) — added SaveChangesAsync before referencing persisted entities (src/StokPlus.Infrastructure/DbSeeder.cs)
- tools/per-file-merged-coverage.js: merges multiple Cobertura files into one per-file table (options: --assembly, --exclude, --check=NN gate)
- docs/testing.md: structure, run/coverage commands, exclusions, verified results
- Coverage: 129/129 tests (83 unit + 46 integration). Merged, excluding generated EF migrations: 95.1% (1075/1130) — Application 98.9%, Infrastructure 98.6%, Domain 87.1%, Api 87.0%. Raw incl. migrations: 47.1% (1075/2280). Gate `--check=80` passes; per-suite `-p:Threshold=80 -p:ExcludeByFile="**/Migrations/**"` passes both projects
- Open: Testcontainers (MSSQL) — no Docker in this environment; k6 run + performance results table (Phase 6); CI wiring of the coverage gate (Phase 8)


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
