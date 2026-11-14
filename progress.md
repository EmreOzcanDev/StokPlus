# Progress Log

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
