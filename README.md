# StokPlus — Inventory & Order Management System

A .NET 8 clean-architecture Web API with a React + TypeScript admin panel for managing catalog, stock, orders, and sales reports. JWT authentication with Admin / Manager / Staff roles.

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        UI[StokPlus Admin<br/>React 19 + TypeScript<br/>TanStack Query · RHF + Zod · Recharts]
    end

    subgraph "StokPlus API (ASP.NET Core 8)"
        CTRL[Controllers<br/>/api/auth · /api/products · /api/stock<br/>/api/orders · /api/customers · /api/reports · /api/users]
        AUTH[JWT bearer + authorization policies<br/>Admin &gt; Manager &gt; Staff]
        CTRL --- AUTH
    end

    subgraph "Application (MediatR + FluentValidation)"
        HANDLERS[Commands / Queries / Validators]
    end

    subgraph "Domain"
        ENT[Entities: User, Product, Category, Supplier,<br/>Warehouse, StockMovement, Order, OrderItem,<br/>Customer + domain rules]
    end

    subgraph "Infrastructure (EF Core)"
        DB[(Azure SQL /<br/>MSSQL via docker-compose)]
        SEED[DbSeeder]
        JWT[JwtTokenService<br/>access + rotating refresh]
    end

    UI -- HTTPS + Bearer token --> CTRL
    CTRL --> HANDLERS
    HANDLERS --> ENT
    HANDLERS --> DB
    AUTH --> JWT
```

Dependency direction: `Api → Application → Domain ← Infrastructure`. Controllers never touch EF; handlers contain all business logic.

## Repository layout

```
src/
  StokPlus.Domain/          entities, enums, domain rules (no dependencies)
  StokPlus.Application/     MediatR handlers + FluentValidation, per bounded context
  StokPlus.Infrastructure/  EF Core (StokDbContext), migrations, JWT, DbSeeder, AddInfrastructure
  StokPlus.Api/             controllers ([Authorize] policies), Program.cs (JWT, fallback policy, ProblemDetails, Swagger)
web/stokplus-admin/         React 19 + TS (Vite) admin panel
tests/
  StokPlus.UnitTests/       unit tests (domain, application, infrastructure)
  StokPlus.IntegrationTests/ WebApplicationFactory + EF InMemory API tests
tools/
  StokPlus.SeedTool/        Bogus data seeder (~1.2M order items)
  per-file-merged-coverage.js  cobertura merge + 80% gate
deploy/
  docker-compose.yml        local MSSQL
  Dockerfile.api / Dockerfile.admin
k6/sales-report.js          performance script (baseline vs optimized)
docs/                       performance.md, testing.md
azure-pipelines.yml         build → test (coverage gate) → ACR → Azure SQL migrations → App Service deploy → /health smoke
```

## Getting started (local)

Prerequisites: .NET 8 SDK, Node 20+, Docker.

```bash
# 1. Database
docker compose -f deploy/docker-compose.yml up -d

# 2. API (applies migrations + seeds admin/manager/staff users, catalog, warehouses)
cd src/StokPlus.Api
dotnet run          # http://localhost:5000, Swagger at /swagger

# 3. Admin panel
cd web/stokplus-admin
npm install
npm run dev         # http://localhost:5173, VITE_API_URL configurable
```

## Demo credentials

Seeded by `DbSeeder` on startup:

| Role    | Username  | Password    | Access |
|---------|-----------|-------------|--------|
| Admin   | `admin`   | `Admin123!`  | Everything, including `GET/PATCH /api/users` |
| Manager | `manager` | `Manager123!`| Catalog/stock/customers writes + reports (no user management) |
| Staff   | `staff`   | `Staff123!`  | Read-only (writes return 403) |

**Live demo:** pending — the demo link will be published here after the first Azure pipeline run (see `azure-pipelines.yml`; App Services `stokplus-api` / `stokplus-admin`).

**Screenshots:** pending — to be captured from the live deployment and added to `docs/screenshots/`.

## API surface

| Area | Endpoints | Notes |
|------|-----------|-------|
| Auth | `POST /api/auth/login`, `POST /api/auth/refresh`, `GET /api/auth/me`, `POST /api/auth/register` | JWT access + rotating refresh tokens; register: Admin only |
| Catalog | `GET/POST /api/categories`, `/api/suppliers`, `/api/warehouses`, `/api/products` | writes: Manager+ |
| Stock | `GET /api/stock`, `POST /api/stock/adjust`, `POST /api/stock/transfer`, `GET /api/stock/movements` | 409 insufficient stock, 422 same-warehouse |
| Orders | `POST /api/orders`, `GET /api/orders`, `POST /api/orders/{id}/reserve|ship|complete|cancel` | pending → reserved → shipped → completed; row-version 409 |
| Customers | `GET/POST /api/customers` | writes: Manager+ |
| Reports | `GET /api/reports/sales?from=&to=` (baseline), `GET /api/reports/sales/optimized?from=&to=` | optimized: server-side GroupBy/Sum + covering indexes |
| Users | `GET /api/users`, `PATCH /api/users/{id}/role` | Admin only |

Errors use RFC 7807 `ProblemDetails` with FluentValidation messages. `GET /health` for liveness.

## Testing

```bash
dotnet test StokPlus.slnx                                  # 132 tests: 83 unit + 49 integration
cd web/stokplus-admin && npx vitest run                    # 8 admin-panel tests
```

CI gates on ≥ 80% total line coverage with coverlet: unit tests alone (94.1%) and unit + integration merged via `MergeWith` (95.2%), excluding generated EF migrations. Exact commands and per-assembly numbers: [docs/testing.md](docs/testing.md). Integration tests run against EF InMemory (Docker-free).

## Performance

[docs/performance.md](docs/performance.md) documents the baseline vs optimized sales report:
server-side `GroupBy`/`Sum` + `AsNoTracking` projections + covering indexes `Orders(OrderDate) INCLUDE (Status, TotalAmount)` and `OrderItems(OrderId) INCLUDE (ProductId, Quantity, UnitPrice)`.
Measured with `k6/sales-report.js` (5 VUs) on ~1.2M order items seeded by `tools/StokPlus.SeedTool`: **p95 2.21 s → 111 ms**.

## CI/CD

`azure-pipelines.yml` (Azure DevOps): restore/build → unit + integration tests with an 80% coverlet gate → build & push `stokplus/api` + `stokplus/admin` images to ACR → `dotnet ef database update` against Azure SQL → deploy both container App Services (app settings from the `stokplus-azure` variable group's secret variables) → `curl /health` smoke test.

It runs on a self-hosted Linux agent (`deploy/agent/`, a container using the host's Docker). `deploy/azure/provision.ps1` creates the resource group (ACR Basic, B1 Linux plan, two Web Apps for Containers, Azure SQL free offer), the service principal, and the DevOps service connections and variable group; `deploy/azure/teardown.ps1` removes them.
