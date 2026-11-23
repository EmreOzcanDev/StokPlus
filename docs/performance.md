# StokPlus — Sales Report Performance

## Problem

`GET /api/reports/sales?from=...&to=...` is the slowest endpoint once the
database contains hundreds of thousands of order items. The baseline handler
(`SalesReportHandler` in `src/StokPlus.Application/Reports/Reports.cs`) loads
every order and item in the date window into memory via `Include(o => o.Items)`
and aggregates in C#.

## Optimization

`OptimizedSalesReportHandler` (same file) pushes the aggregation into SQL Server:

- `AsNoTracking()` + `Select` projections — no entity materialization or change tracking.
- `OrderItems.GroupBy(ProductId)` with `Sum(Quantity)` / `Sum(UnitPrice * Quantity)`
  translated to SQL — one row per product comes back (50 rows) instead of every
  order line in the window (~280k rows for 90 days). Product names are then
  fetched for those ids in a second small query.
- Covering indexes (migration `CoveringSalesReportIndexes`, configured in `StokDbContext.cs`):
  - `IX_Orders_OrderDate_Included` — `Orders(OrderDate) INCLUDE (Status, TotalAmount)`.
    `Status` is an included column rather than a key column because the report filters
    with `Status != Cancelled`, which cannot seek on a leading `Status` key.
  - `IX_OrderItems_OrderId_Included` — `OrderItems(OrderId) INCLUDE (ProductId, Quantity, UnitPrice)`,
    so the join + aggregate never touches the clustered index.

Endpoints:

| Endpoint | Implementation |
|---|---|
| `GET /api/reports/sales` | Baseline (in-memory aggregation) |
| `GET /api/reports/sales/optimized` | Server-side aggregate |

Both require `Manager` role or above (`ManagerOrAbove` policy on `ReportsController`).

## Seeding

```powershell
# Start the database and run the API once (it creates the schema), then:
dotnet run --project tools/StokPlus.SeedTool -c Release `
  -- "Server=localhost,14330;Database=StokPlus;User Id=sa;Password=StokPlusPass123!;TrustServerCertificate=True" `
  120000
# -> 120,000 orders, ~1.2M order items (8-12 lines each), dates over 365 days (~80 s)
```

The tool is idempotent-safe: it aborts if orders already exist, and reuses
categories/products/warehouses left over from an interrupted run.

## Measuring (k6)

```bash
# Get an admin token, then:
STOK_TOKEN=<jwt> k6 run k6/sales-report.js

# Without a local k6 install, against the API container on the compose network:
docker run --rm --network deploy_default -v "$PWD/k6:/scripts" \
  -e STOK_TOKEN=<jwt> -e BASE=http://<api-container>:8080 grafana/k6 run /scripts/sales-report.js
```

The script runs two sequential 50-second ramps (5 VUs) — baseline, then
optimized starting at 55 s — over a 90-day window. Thresholds:

- baseline p95 < 5000 ms (documented slow, not a hard gate)
- optimized p95 < 1000 ms

Compare the `http_req_duration{endpoint:baseline}` vs
`http_req_duration{endpoint:optimized}` p50/p95 lines in the summary.

## Results

Measured 2026-11-23: `deploy/Dockerfile.api` image + SQL Server 2022 (Developer)
from `deploy/docker-compose.yml`, both in Docker Desktop on one Windows dev machine;
120,000 orders / 1,199,960 order items; 90-day window (28,102 orders); k6 5 VUs.
Both endpoints return identical totals.

| Metric (k6, 5 VUs) | Baseline `/sales` | Optimized `/sales/optimized` |
|---|---|---|
| p50 | 1.88 s | 87 ms |
| p95 | 2.21 s | 111 ms |
| p99 | 2.28 s | 123 ms |
| max | 2.39 s | 166 ms |

**p95: 2.21 s → 111 ms (~20×).** Absolute numbers depend on hardware; re-run on the target environment.

Where the gain comes from (single-request medians, same data, API run locally):

| Indexes | Baseline | Optimized query |
|---|---|---|
| No report indexes (plain FK index on `OrderItems.OrderId`) | 1000 ms | 48 ms |
| Original `Orders(Status, OrderDate)` + `OrderItems(OrderId)` without includes | 1011 ms | 47 ms |
| Covering `Orders(Status, OrderDate) INCLUDE (TotalAmount)` + `OrderItems(OrderId) INCLUDE (...)` | 999 ms | 33 ms |
| **Covering `Orders(OrderDate) INCLUDE (Status, TotalAmount)` + `OrderItems(OrderId) INCLUDE (...)`** (shipped) | 998 ms | **29 ms** |

The LINQ rewrite (server-side `GroupBy`/`Sum` + projections) accounts for ~20×; the
covering indexes add a further ~1.6× on the optimized query. The baseline is
insensitive to indexes because it is dominated by materializing ~280k tracked entities.
