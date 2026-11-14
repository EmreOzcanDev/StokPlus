# Findings & Decisions

## Requirements
- Greenfield StokPlus: inventory and order management system (source: SPEC.md)
- Backend: .NET 8, clean architecture — `StokPlus.Domain`, `StokPlus.Application` (MediatR, FluentValidation), `StokPlus.Infrastructure` (EF Core, JWT), `StokPlus.Api` (controllers, ProblemDetails, Swagger)
- DB: EF Core + MSSQL
- Auth: JWT access + refresh tokens; Admin / Manager / Staff roles enforced via policies
- Domain entities: Product, Category, Supplier, Warehouse, StockItem, StockMovement, Customer, Order, OrderItem, User
- Order lifecycle: reserve → ship → release stock, row-version concurrency
- Frontend: `web/stokplus-admin` — Vite, React, TypeScript, TanStack Query, React Hook Form + Zod, Recharts; pages: login, dashboard, catalog, stock, orders, users, role-aware UI
- Sales report: naive baseline → seed ~1.2M items (Bogus) → k6 p95 baseline → optimize (AsNoTracking, Select projections, server-side GroupBy, indexes `Orders(Status, OrderDate)`, `OrderItems(OrderId) INCLUDE(...)`) → re-measure → `docs/performance.md`
- Tests: xUnit, FluentAssertions, NSubstitute, WebApplicationFactory + Testcontainers (MSSQL); coverlet coverage gate at 80%
- CI/CD: Dockerfiles in `deploy/`, ACR, App Service, Azure SQL, Key Vault, root `azure-pipelines.yml` (build/test → push → migrations bundle → deploy → smoke `/health`)
- Deliverables: README with architecture diagram, screenshots, demo link, per-role demo credentials

## Research Findings
- Milestone order from SPEC.md: Foundation → Auth → Catalog/Stock → Orders → Admin panel → Reports/Perf → Coverage → CI/CD Azure → Polish
- SPEC.md references a detailed plan at `C:\Users\pilen\Desktop\DaPlan\StokPlus-Plan.md` (not accessible from this machine) — SPEC.md summary is the working source of truth

## Technical Decisions
| Decision | Rationale |
|----------|-----------|
| One phase per spec milestone (9 phases) | Matches SPEC.md todos and dependency order |
| Each phase ends with an explicit verify command | Per user requirement; makes phase completion testable |

## Issues Encountered
| Issue | Resolution |
|-------|------------|

## Resources
- SPEC.md (project root)

## CS0029 Investigation (resolved 2026-07-09)

### Root cause 1 — Controller list endpoints
- ASP.NET Core 8's `ActionResult<T>` implicit conversion from `T` **does apply** to class types
  (verified in the real project: all `ActionResult<DTO>` methods compiled).
- The conversion is **NOT applicable when `T` is an interface type** (`IReadOnlyList<DTO>`).
- Exactly the 6 methods declaring `ActionResult<IReadOnlyList<DTO>>` failed (Catalog 17/26/35, Stock 16/20/28).
- No custom `operator` declarations exist in src/ (grep-verified).
- **Rejected hypothesis:** "stripped ref pack" — both StokPlus.Api and the isolated net8.0 test
  resolve the identical `microsoft.aspnetcore.app.ref/8.0.30` DLL; no pack discrepancy exists.
- **Fix applied:** wrap the 6 return expressions in `Ok(...)` (explicit construction; signatures and
  Swagger unchanged; no Application-layer changes).

### Root cause 2 — Program.cs(77,35)
- Exception-handler switch assigned `StatusCodes.Status*` (which are **string** constants) into an
  `int` tuple element, and `ctx.Response.StatusCode = status` assigned a string to an int.
- **Fix applied:** tuple is now `(int code, string title, string detail)` with literal status codes;
  same RFC 7807 payload, same mappings.

### Verification
- `dotnet build StokPlus.slnx --nologo` → **0 errors, 0 warnings** (all 6 projects).
