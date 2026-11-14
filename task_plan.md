# Task Plan: StokPlus — Inventory & Order Management System

## Goal
Build StokPlus end-to-end: .NET 8 clean-architecture Web API (EF Core + MSSQL, JWT roles), React + TS admin panel, measured sales-report performance optimization, xUnit at 80%+ coverage, and an Azure DevOps pipeline shipping Docker images to Azure App Service.

## Next Step
Start Phase 2: Auth (JWT + refresh tokens, role policies, auth integration tests).

## Current Phase
Phase 1

## Phases

### Phase 1: Foundation (Scaffold)
- [x] Create solution: `src/StokPlus.Domain`, `StokPlus.Application` (MediatR, FluentValidation), `StokPlus.Infrastructure` (EF Core, JWT), `StokPlus.Api` (controllers, ProblemDetails, Swagger)
- [x] DbContext + first EF Core migration (`InitialCreate`)
- [x] `deploy/docker-compose.yml` with MSSQL
- [x] Swagger + `/health` endpoint
- **Status:** complete
- **Verify (adapted — Docker unavailable in this environment):** `dotnet build StokPlus.slnx --nologo` → 0 errors ✅; `dotnet test StokPlus.slnx --nologo` → 13/13 passed ✅; `dotnet ef migrations add InitialCreate` ✅ (docker-compose up + curl left for a Docker-capable machine)

### Phase 2: Auth (JWT + Roles)
- [ ] JWT access + refresh tokens
- [ ] Admin / Manager / Staff roles and policies
- [ ] Auth integration tests (WebApplicationFactory)
- **Status:** pending
- **Verify:** `dotnet test --filter FullyQualifiedName~Auth` — expect all auth tests green; token issue/refresh and role-denial cases covered

### Phase 3: Catalog & Stock
- [ ] Categories, suppliers, products, warehouses
- [ ] Stock adjust/transfer operations
- [ ] StockMovement history
- **Status:** pending
- **Verify:** `dotnet test --filter FullyQualifiedName~Stock` — catalog CRUD + movement-history assertions pass

### Phase 4: Orders (Lifecycle)
- [ ] Order lifecycle: reserve → ship → release stock
- [ ] State machine + row-version concurrency
- [ ] Domain and handler tests
- **Status:** pending
- **Verify:** `dotnet test --filter FullyQualifiedName~Order` — state-machine transitions, reservation, and concurrency-conflict tests pass

### Phase 5: Admin Panel (React + TS)
- [ ] `web/stokplus-admin`: Vite, React, TypeScript, TanStack Query, React Hook Form + Zod, Recharts
- [ ] Login, dashboard, catalog, stock, orders, users pages
- [ ] Role-aware UI
- **Status:** pending
- **Verify:** `cd web/stokplus-admin && npm run build && npm test` — clean TS build, component tests pass; `npm run dev` smoke-check login → dashboard

### Phase 6: Reports & Performance
- [ ] Deliberately naive sales report (Include chains, change tracking, in-memory grouping)
- [ ] Seed ~1.2M order items with Bogus
- [ ] k6 baseline p95 measurement
- [ ] Optimize: `AsNoTracking`, `Select` projections, server-side `GroupBy`, indexes on `Orders(Status, OrderDate)` and `OrderItems(OrderId) INCLUDE(...)`
- [ ] Re-measure and document in `docs/performance.md`
- **Status:** pending
- **Verify:** `k6 run k6/sales-report.js` — baseline and post-optimization p95 recorded; compare numbers in `docs/performance.md`

### Phase 7: Test Hardening (Coverage 80%+)
- [ ] Raise xUnit coverage to 80%+
- [ ] Testcontainers (MSSQL) integration tests
- [ ] Coverage gate in CI (coverlet)
- **Status:** pending
- **Verify:** `dotnet test /p:CollectCoverage=true /p:Threshold=80` — coverlet reports ≥80% and the gate passes

### Phase 8: CI/CD & Azure
- [ ] Dockerfiles in `deploy/`
- [ ] ACR, Azure App Service, Azure SQL, Key Vault
- [ ] Root `azure-pipelines.yml`: build/test (coverage gate) → push images → EF migrations bundle against Azure SQL → deploy `AzureWebAppContainer` → smoke `/health`
- **Status:** pending
- **Verify:** Pipeline run succeeds end-to-end, then `curl -fsS https://<app>.azurewebsites.net/health` returns healthy

### Phase 9: Polish
- [ ] README with architecture diagram, screenshots
- [ ] Demo link + per-role demo credentials
- **Status:** pending
- **Verify:** `git status` clean; open README — diagram, screenshots, demo link, and Admin/Manager/Staff credentials all present and link-checked

## Decisions Made
| Decision | Rationale |
|----------|-----------|
| Follow the 9 milestone order from SPEC.md | Spec defines dependencies: foundation → auth → catalog/stock → orders → UI → perf → coverage → CI/CD → polish |
| Legacy root planning files (no named plan) | Single-task project; no parallel plans needed |
| `Ok(...)` wrapper for `ActionResult<IReadOnlyList<T>>` list endpoints | `ActionResult<T>` implicit conversion from `T` (ASP.NET Core 8) is not applicable when `T` is an interface; class/record types convert fine. See findings.md |
| `dotnet-ef` pinned to 8.0.11 global tool | dotnet-ef 11.x cannot load a net8.0 startup project (System.Runtime 10.0.0.0 FileNotFound) |

## Errors Encountered
| Error | Resolution |
|-------|------------|
| CS0029 ×6: `Task<IReadOnlyList<DTO>>` → `Task<ActionResult<IReadOnlyList<DTO>>>` | Wrapped the 6 list-endpoint returns in `Ok(...)` (interface `T` → no implicit conversion) |
| CS0029 Program.cs(77,35): string → int | Exception-handler tuple now `(int code, string title, string detail)` with literal status codes (`StatusCodes.*` are string constants) |
| `dotnet ef` FileNotFound (System.Runtime 10.0.0.0) | dotnet-ef 11.0.0 incompatible with net8.0; installed 8.0.11 |
