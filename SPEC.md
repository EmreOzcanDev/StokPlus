---
name: StokPlus build plan
overview: Greenfield plan to build StokPlus, an inventory and order management system. It has a clean-architecture .NET 8 Web API on EF Core + MSSQL with JWT roles, a React + TypeScript admin panel, a sales-report endpoint whose speedup is measured, xUnit tests at 80% coverage, and an Azure DevOps pipeline that ships Docker images to Azure App Service. The full plan is saved in StokPlus-Plan.md.
todos:
  - id: foundation
    content: Scaffold clean-architecture solution, DbContext, first migration, docker-compose with MSSQL, Swagger, health checks
    status: pending
  - id: auth
    content: Implement JWT + refresh tokens, Admin/Manager/Staff roles and policies, auth integration tests
    status: pending
  - id: catalog-stock
    content: Build categories, suppliers, products, warehouses, stock adjust/transfer and movement history
    status: pending
  - id: orders
    content: Implement order lifecycle with stock reservation, state machine, and domain/handler tests
    status: pending
  - id: admin-panel
    content: "Build React + TS admin panel: login, dashboard, catalog, stock, orders, users, role-aware UI"
    status: pending
  - id: perf
    content: Naive sales report, Bogus large seed, k6 baseline, LINQ rewrite + indexes, re-measure, docs/performance.md
    status: pending
  - id: coverage
    content: Raise xUnit coverage to 80%+ with Testcontainers integration tests and add coverage gate
    status: pending
  - id: cicd-azure
    content: Dockerfiles, ACR, App Service, Azure SQL, Key Vault, azure-pipelines.yml with build/test/push/migrate/deploy
    status: pending
  - id: polish
    content: README with architecture diagram, screenshots, demo link and per-role demo credentials
    status: pending
isProject: false
---

# StokPlus Build Plan

The full, detailed plan is in [StokPlus-Plan.md](C:\Users\pilen\Desktop\DaPlan\StokPlus-Plan.md). This is the summary.

## Architecture
- `src/StokPlus.Domain`, `StokPlus.Application` (MediatR, FluentValidation), `StokPlus.Infrastructure` (EF Core, JWT), and `StokPlus.Api` (controllers, ProblemDetails, Swagger).
- `web/stokplus-admin`: Vite, React, TypeScript, TanStack Query, React Hook Form + Zod, Recharts.
- `deploy/` holds the Dockerfiles and docker-compose. `azure-pipelines.yml` sits at the root.

## Key pieces
- **Domain:** Product, Category, Supplier, Warehouse, StockItem, StockMovement, Customer, Order, OrderItem, User. The order lifecycle reserves, ships and releases stock, with row-version concurrency.
- **Auth:** JWT access and refresh tokens, with Admin, Manager and Staff roles enforced through policies.
- **Sales report performance:** first write a deliberately naive version (Include chains, change tracking, in-memory grouping). Seed about 1.2M order items with Bogus and measure the baseline p95 with k6. Then optimize with `AsNoTracking`, `Select` projections, server-side `GroupBy`, and indexes on `Orders(Status, OrderDate)` and `OrderItems(OrderId) INCLUDE(...)`. Re-measure and document the results in `docs/performance.md`.
- **Tests:** xUnit, FluentAssertions, NSubstitute, and WebApplicationFactory with Testcontainers (MSSQL). Coverage is measured with coverlet, and the pipeline fails below 80%.
- **CI/CD:** the pipeline runs build and test with the coverage gate, then pushes Docker images to ACR, then runs an EF migrations bundle against Azure SQL, then deploys with AzureWebAppContainer to App Service, then smoke-tests `/health`.

## Milestones
Foundation, then auth, then catalog and stock, then orders, then the admin panel, then reports and performance, then test hardening, then CI/CD and Azure, then polish.
