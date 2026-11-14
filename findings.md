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
