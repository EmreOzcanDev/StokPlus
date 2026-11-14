# StokPlus — Sales Report Performance

## Problem

`GET /api/reports/sales?from=...&to=...` is the slowest endpoint once the
database contains hundreds of thousands of order items. The baseline handler
(`SalesReportHandler` in `src/StokPlus.Application/Reports/Reports.cs`) loads
every order and item in the date window into memory via `Include(o => o.Items)`
and aggregates in C#.

## Optimization

`OptimizedSalesReportHandler` (same file) replaces that with a single
server-side aggregate:

- `AsNoTracking()` — no change tracking overhead.
- `Where` on `OrderDate`/`Status` — sargable, hits the index
  `Orders(Status, OrderDate)` (`StokDbContext.cs`, entity configuration).
- `GroupBy` + `Sum` pushed to MSSQL — only one row per product comes back.
- `OrderItems` covered by index `IX_OrderItems_OrderId_Included`
  (`OrderId` key) — the join stays in the index for the aggregate.

Endpoints:

| Endpoint | Implementation |
|---|---|
| `GET /api/reports/sales` | Baseline (in-memory aggregation) |
| `GET /api/reports/sales/optimized` | Server-side aggregate |

Both require `Manager` role or above (route-level gate in `Program.cs`).

## Seeding

```powershell
# Start the database (docker-compose up -d)
dotnet run --project tools/StokPlus.SeedTool `
  -- "Server=localhost,14330;Database=StokPlus;User Id=sa;Password=StokPlus!2026;TrustServerCertificate=True" `
  -- 120000
# -> 120,000 orders, ~1.1M order items (8-12 lines each), dates over 365 days
```

The tool is idempotent-safe: it aborts if orders already exist.

## Measuring (k6)

```bash
# Get an admin token, then:
STOK_TOKEN=<jwt> k6 run k6/sales-report.js
```

The script runs two sequential 50-second ramps (5 VUs) — baseline then
optimized — over a 90-day window. Thresholds:

- baseline p95 < 5000 ms (documented slow, not a hard gate)
- optimized p95 < 1000 ms

Compare the `http_req_duration{endpoint:baseline}` vs
`http_req_duration{endpoint:optimized}` p50/p95 lines in the summary.

## Results

_Fill in after running k6 against the seeded database:_

| Metric | Baseline | Optimized |
|---|---|---|
| p50 | | |
| p95 | | |
| max | | |
