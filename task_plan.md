# Task Plan: StokPlus — Inventory & Order Management System

## Goal
Build StokPlus end-to-end: .NET 8 clean-architecture Web API (EF Core + MSSQL, JWT roles), React + TS admin panel, measured sales-report performance optimization, xUnit at 80%+ coverage, and an Azure DevOps pipeline shipping Docker images to Azure App Service.

## Next Step
All 9 phases complete (code). Remaining runtime items need a Docker/Azure-capable environment: k6 performance run (Phase 6), first pipeline run + live demo link + screenshots (Phases 8/9), Testcontainers (Phase 7).

## Current Phase
All phases complete → project in maintenance mode

## Phases

### Phase 1: Foundation (Scaffold)
- [x] Create solution: `src/StokPlus.Domain`, `StokPlus.Application` (MediatR, FluentValidation), `StokPlus.Infrastructure` (EF Core, JWT), `StokPlus.Api` (controllers, ProblemDetails, Swagger)
- [x] DbContext + first EF Core migration (`InitialCreate`)
- [x] `deploy/docker-compose.yml` with MSSQL
- [x] Swagger + `/health` endpoint
- **Status:** complete
- **Verify (adapted — Docker unavailable in this environment):** `dotnet build StokPlus.slnx --nologo` → 0 errors ✅; `dotnet test StokPlus.slnx --nologo` → 13/13 passed ✅; `dotnet ef migrations add InitialCreate` ✅ (docker-compose up + curl left for a Docker-capable machine)

### Phase 2: Auth (JWT + Roles)
- [x] JWT access + refresh tokens (rotating; `JwtTokenService` in Infrastructure.Security)
- [x] Admin / Manager / Staff roles and policies (role-rank middleware in Program.cs; gates: catalog/stock/customers writes + reports require Manager+)
- [x] Auth integration tests (WebApplicationFactory + EF InMemory)
- **Status:** complete
- **Verify:** `dotnet test --filter FullyQualifiedName~Auth` → 12/12 passed ✅ (login, wrong password 401, unknown user 401, refresh + rotation + replay 401, invalid refresh 401, me 200/401, unauthenticated 401, staff read 200, staff write 403, manager write passes gate, manager reports passes gate)

### Phase 3: Catalog & Stock
- [x] Categories, suppliers, products, warehouses (handlers + 10 catalog integration tests)
- [x] Stock adjust/transfer operations (9 stock integration tests incl. 409 insufficient, 422 same-warehouse)
- [x] StockMovement history (In/Out/TransferIn/TransferOut recorded + queryable)
- **Status:** complete
- **Verify:** `dotnet test --filter FullyQualifiedName~Catalog|FullyQualifiedName~Stock` → 22/22 passed ✅

### Phase 4: Orders (Lifecycle)
- [x] Order lifecycle: reserve → ship → release stock
- [x] State machine + row-version concurrency (RowVersion on Order; 409 on conflict)
- [x] Integration tests: create/ship/complete, stock reservation, 409 insufficient stock
- **Status:** complete
- **Verify:** `dotnet test --filter FullyQualifiedName~Orders` → 10/10 passed ✅; full suite 54/54 passed ✅
  - Note: OrderTests fixture seeds role `Admin` (auth architecture requires Manager+ for these endpoints; `Staff` gets 403)

### Phase 5: Admin Panel (React + TS)
- [x] `web/stokplus-admin`: Vite, React, TypeScript, TanStack Query, React Hook Form + Zod, Recharts
- [x] Login, dashboard, catalog, stock, orders, users pages
- [x] Role-aware UI (Staff read-only forms hidden; Users page Admin-only via nav + page guard + API gate)
- [x] New admin-only `GET/PATCH /api/users` endpoint (UsersController) + 5 integration tests
- **Status:** complete
- **Verify:** `cd web/stokplus-admin && npm run build && npm test` → clean TS build ✅, 4/4 component tests ✅; `dotnet test` → 59/59 ✅ (incl. 5 users tests); `npm run dev` smoke-check deferred (needs live API + browser)

### Phase 6: Reports & Performance
- [x] Deliberately naive sales report (Include chains, in-memory grouping) — `SalesReportHandler` (Phase 1)
- [x] Seed ~1.2M order items with Bogus — `tools/StokPlus.SeedTool` (120k orders × 8-12 lines, 365-day spread, aborts if orders exist)
- [x] k6 baseline p95 measurement — `k6/sales-report.js` (two 50s @ 5 VU ramps; thresholds: baseline p95 < 5000ms, optimized p95 < 1000ms)
- [x] Optimize: `AsNoTracking`, server-side `GroupBy`/`Sum` — `OptimizedSalesReportHandler`; indexes `Orders(Status, OrderDate)` + `IX_OrderItems_OrderId_Included` in `StokDbContext.cs`, present in `InitialCreate` migration
- [x] Document in `docs/performance.md` — endpoints, seed + k6 instructions; results table to fill after live k6 run
- **Status:** code complete (k6 measurement deferred — no Docker/SQL Server in this environment, same as Phase 1)
- **Verify:** `dotnet build` clean ✅; `dotnet test` 59/59 ✅; k6 run + results table pending a Docker-capable machine

### Phase 7: Test Hardening (Coverage 80%+)
- [x] Raise xUnit coverage to 80%+ (129/129 tests: 83 unit + 46 integration)
- [x] Coverage gate (coverlet) — verified passing; wired into the pipeline in Phase 8
- **Status:** complete
- **Verify:** merged coverage **95.1%** (1075/1130 lines) excluding generated EF migrations — every assembly ≥ 87.0%; raw incl. migrations 47.1% (1075/2280). Gate: `node tools/per-file-merged-coverage.js tests/coverage/*.cobertura.xml --exclude=Migrations --check=80` → exit 0 ✅; per-suite `dotnet test -p:CollectCoverage=true -p:Threshold=80 -p:ThresholdType=minimum -p:ExcludeByFile="**/Migrations/**"` passes both test projects ✅. Details in `docs/testing.md`

### Phase 8: CI/CD & Azure
- [x] `deploy/Dockerfile.api` (multi-stage .NET 8, non-root) + `deploy/Dockerfile.admin` (node build → nginx) + root `.dockerignore`
- [x] `azure-pipelines.yml`: restore/build → unit + integration tests with 80% coverage gate (coverlet, `ExcludeByFile="**/Migrations/**"`) + Cobertura publish → build/push `stokplus/api` + `stokplus/admin` to ACR → `dotnet ef database update` (dotnet-ef 8.0.11) against Azure SQL → deploy both container App Services (`AzureWebAppDeployment@v1`, `WebAppType: container`) + app settings from Key Vault variable group → `curl /health` smoke
- **Status:** code complete (pipeline run + smoke deferred — no Azure subscription / Docker in this environment)
- **Verify:** YAML parses (2 stages: Build 3 jobs, Deploy 1 job) ✅; Dockerfiles standard multi-stage; end-to-end pipeline run pending an Azure-provisioned environment

### Phase 9: Polish
- [x] `README.md`: mermaid architecture diagram, repository layout, local quick-start (docker-compose + dotnet run + Vite), API surface table, testing + coverage commands, performance + CI/CD pointers
- [x] Per-role demo credentials table (admin/`Admin123!`, manager/`Manager123!`, staff/`Staff123!` — from `DbSeeder`)
- **Status:** complete (live-demo artifacts deferred)
- **Verify (adapted):** `git status` clean ✅; README contains mermaid diagram ✅, per-role credentials ✅, local run instructions ✅; demo link + screenshots pending first Azure deployment

## Decisions Made
| Decision | Rationale |
|----------|-----------|
| Follow the 9 milestone order from SPEC.md | Spec defines dependencies: foundation → auth → catalog/stock → orders → UI → perf → coverage → CI/CD → polish |
| Legacy root planning files (no named plan) | Single-task project; no parallel plans needed |
| `Ok(...)` wrapper for `ActionResult<IReadOnlyList<T>>` list endpoints | `ActionResult<T>` implicit conversion from `T` (ASP.NET Core 8) is not applicable when `T` is an interface; class/record types convert fine. See findings.md |
| `dotnet-ef` pinned to 8.0.11 global tool | dotnet-ef 11.x cannot load a net8.0 startup project (System.Runtime 10.0.0.0 FileNotFound) |
| `UserContext` static replaced by passing identity via `GetCurrentUserQuery(Username)` | static mutable state is racy across concurrent requests; Application layer has no ASP.NET reference, so controller passes `User` claim value into the query |
| Read identity from `ClaimTypes.NameIdentifier`, not `sub` or `Name` | .NET 8's JsonWebTokenHandler maps the `sub` claim to `ClaimTypes.NameIdentifier` (verified empirically: principal contains `nameidentifier`, not `name`/`sub`) |
| Role gate matches actual controller routes (`/api/categories`, `/api/suppliers`, `/api/warehouses`, `/api/products`), not `/api/catalog` | CatalogController is `[Route("api")]`; the old `/api/catalog` prefix never matched, leaving staff able to write catalog |
| Integration tests use EF InMemory via `TestDbContext : StokDbContext` | Docker unavailable; last-registration-wins override of `AppDbContext` |
| `CreateProductHandler` resolves category name on create | DTO contract includes `CategoryName`; was returning null |
| Stock tests use unique `runId` suffixes per test | One InMemory DB per test class; fixed names collided across tests |
| 80% coverage target measured excluding `src/StokPlus.Infrastructure/Migrations/**` | 1,150 lines of generated EF code (migration + Designer + ModelSnapshot) would dominate the metric; standard practice. Raw number (47.1%) documented alongside scoped (95.1%) in `docs/testing.md` |

## Errors Encountered
| Error | Resolution |
|-------|------------|
| CS0029 ×6: `Task<IReadOnlyList<DTO>>` → `Task<ActionResult<IReadOnlyList<DTO>>>` | Wrapped the 6 list-endpoint returns in `Ok(...)` (interface `T` → no implicit conversion) |
| CS0029 Program.cs(77,35): string → int | Exception-handler tuple now `(int code, string title, string detail)` with literal status codes (`StatusCodes.*` are string constants) |
| `dotnet ef` FileNotFound (System.Runtime 10.0.0.0) | dotnet-ef 11.0.0 incompatible with net8.0; installed 8.0.11 |
| `DbSeeder.SeedAsync` crashed on an empty DB ("Sequence contains no elements" at DbSeeder.cs:43) | Queried `db.Categories` (store) before `SaveChangesAsync`, so unsaved categories were invisible to `.First()`; supplier `Id` was 0 when used as `Product.SupplierId` FK. Found by new `DbSeederTests`; fixed with `SaveChangesAsync` before referencing persisted entities (src/StokPlus.Infrastructure/DbSeeder.cs) |
| Coverlet wrote `coverage.cobertura.xml` into `tests/StokPlus.UnitTests/tests/...` | Relative `CoverletOutput` resolves against the project directory; use absolute paths |

## Deferred (blocked: no Docker/Azure in this environment)
- Testcontainers (MSSQL) integration tests — EF InMemory used instead (Phases 1/6/7); run when Docker is available
- k6 performance run → results table in docs/performance.md — needs live MSSQL + seeded ~1.2M items
- First Azure pipeline run → live demo link + screenshots (README placeholders) — needs Azure subscription + ACR/App Service/SQL/Key Vault provisioned
