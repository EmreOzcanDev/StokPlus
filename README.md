# StokPlus — Inventory & Order Management System

StokPlus is an inventory and order management system consisting of a .NET 8 Web API built on clean architecture and a React + TypeScript admin panel.

## Features

- Catalog management: products, categories, suppliers, and warehouses
- Stock adjustments, warehouse transfers, and movement history
- Order lifecycle: pending → reserved → shipped → completed, with cancellation
- Customer records and sales reports
- JWT authentication with Admin, Manager, and Staff roles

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

Dependency direction: `Api → Application → Domain ← Infrastructure`. Controllers do not access EF Core directly; business logic resides in the application handlers and domain rules.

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
  per-file-merged-coverage.js  Cobertura merge + 80% gate
deploy/
  docker-compose.yml        local MSSQL
  Dockerfile.api / Dockerfile.admin
  agent/                    self-hosted Linux build agent
  azure/                    provision and teardown scripts
k6/sales-report.js          performance script (baseline vs optimized)
docs/                       performance.md, testing.md
azure-pipelines.yml         build → test (coverage gate) → ACR → Azure SQL migrations → App Service deploy → /health smoke
```

## Getting started

Prerequisites: .NET 8 SDK, Node.js 20+, and Docker. All commands start from the repository root.

**1. Start the database**

```bash
docker compose -f deploy/docker-compose.yml up -d
```

**2. Run the API**

```bash
dotnet run --project src/StokPlus.Api
```

The API applies migrations and seeds users, catalog data, and warehouses. It listens on <http://localhost:5000>, with Swagger at `/swagger`.

**3. Run the admin panel** (in a second terminal)

```bash
cd web/stokplus-admin
npm install
npm run dev
```

The panel is served at <http://localhost:5173>. The API address is configurable through `VITE_API_URL`.

## Demo accounts

`DbSeeder` creates the following accounts on startup. They are intended for local development and demonstration only.

| Role    | Username  | Password      | Access |
|---------|-----------|---------------|--------|
| Admin   | `admin`   | `Admin123!`   | Full access, including user management |
| Manager | `manager` | `Manager123!` | Catalog, stock, and customer writes, plus reports |
| Staff   | `staff`   | `Staff123!`   | Read-only (writes return 403) |

## API overview

| Area | Endpoints | Notes |
|------|-----------|-------|
| Auth | `POST /api/auth/login`, `POST /api/auth/refresh`, `GET /api/auth/me`, `POST /api/auth/register` | JWT access + rotating refresh tokens; registration is Admin only |
| Catalog | `GET/POST /api/categories`, `/api/suppliers`, `/api/warehouses`, `/api/products` | writes: Manager+ |
| Stock | `GET /api/stock`, `POST /api/stock/adjust`, `POST /api/stock/transfer`, `GET /api/stock/movements` | 409 insufficient stock, 422 same-warehouse |
| Orders | `POST /api/orders`, `GET /api/orders`, `POST /api/orders/{id}/reserve\|ship\|complete\|cancel` | pending → reserved → shipped → completed; row-version 409 |
| Customers | `GET/POST /api/customers` | writes: Manager+ |
| Reports | `GET /api/reports/sales?from=&to=` (baseline), `GET /api/reports/sales/optimized?from=&to=` | optimized: server-side GroupBy/Sum + covering indexes |
| Users | `GET /api/users`, `PATCH /api/users/{id}/role` | Admin only |

Errors are returned as RFC 7807 `ProblemDetails` with FluentValidation messages. `GET /health` provides a liveness check.

## Testing

```bash
dotnet test StokPlus.slnx                                  # 132 tests: 83 unit + 49 integration
(cd web/stokplus-admin && npx vitest run)                  # 8 admin-panel tests
```

CI requires at least 80% total line coverage, measured with coverlet and excluding generated EF migrations. Current coverage is 94.1% for unit tests alone and 95.2% for unit and integration tests merged via `MergeWith`. Exact commands and per-assembly numbers: [docs/testing.md](docs/testing.md). Integration tests run against EF InMemory (Docker-free).

## Performance

The optimized sales report uses server-side `GroupBy`/`Sum` + `AsNoTracking` projections + covering indexes `Orders(OrderDate) INCLUDE (Status, TotalAmount)` and `OrderItems(OrderId) INCLUDE (ProductId, Quantity, UnitPrice)`.

Measured with `k6/sales-report.js` (5 VUs) on ~1.2M order items seeded by `tools/StokPlus.SeedTool`, **p95 latency fell from 2.21 s to 111 ms**. See [docs/performance.md](docs/performance.md) for details.

## CI/CD

The Azure DevOps pipeline (`azure-pipelines.yml`) runs these stages:

1. Restore and build
2. Unit and integration tests with the 80% coverage gate
3. Build and push the `stokplus/api` and `stokplus/admin` images to Azure Container Registry
4. Apply EF Core migrations to Azure SQL
5. Deploy both container App Services, with settings from the secret variables in the `stokplus-azure` variable group
6. Smoke test against `/health`

The pipeline runs on a self-hosted Linux agent (`deploy/agent/`, a container using the host's Docker). `deploy/azure/provision.ps1` creates the resource group (ACR Basic, B1 Linux plan, two Web Apps for Containers, Azure SQL free offer), the service principal, and the DevOps service connections and variable group; `deploy/azure/teardown.ps1` removes them.
