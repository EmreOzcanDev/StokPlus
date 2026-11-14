# Progress Log

## Session: 2026-07-09

### Current Status
- **Phase:** 1 - Foundation (Scaffold)
- **State:** Controlled debugging pass complete — clean build achieved.

### Actions Taken
- Scaffolded solution `StokPlus.slnx` (6 projects): Domain, Application, Infrastructure, Api, UnitTests, IntegrationTests
- Implemented Domain entities/enums, Application (MediatR + FluentValidation), Infrastructure (EF Core, JWT, seeder), Api (controllers, ProblemDetails, Swagger)
- Build error rounds 1–4 fixed (nullable, PBKDF2, FluentValidation 11 API, xunit 2.8.2, ICollection indexer, etc.)
- **CS0029 controlled debugging pass (user-mandated 10 rules):**
  1. Inspected all 6 `.csproj` files → all `net8.0`; Api uses `Microsoft.NET.Sdk.Web`
  2. Verified resolved references: StokPlus.Api → `microsoft.aspnetcore.app.ref/8.0.30` (identical to isolated test — pack-discrepancy hypothesis rejected)
  3. Inspected CatalogController, StockController, Program.cs, DTO definitions
  4. Root cause 1: `ActionResult<T>` implicit conversion from `T` (ASP.NET Core 8) does not apply when `T` is an interface (`IReadOnlyList<DTO>`); class/record types convert fine
  5. Root cause 2: Program.cs exception handler assigned `StatusCodes.*` (string constants) into int tuple elements → `ctx.Response.StatusCode = status` (string→int)
- **Fixes applied (minimal, no architecture/auth changes):**
  - 6 controller list methods now return `Ok(await _mediator.Send(...))`
  - Program.cs handler tuple → `(int code, string title, string detail)` with literal codes

### Test Results
| Test | Expected | Actual | Status |
|------|----------|--------|--------|
| Plan validation (check-complete.sh --validate) | PASS | "Plan format valid (9 phases)" | PASS |
| `dotnet build StokPlus.slnx --nologo` | 0 errors | 0 errors, 0 warnings | PASS |

### Errors
| Error | Resolution |
|-------|------------|
| CS0029 ×6 controllers (`IReadOnlyList<T>` → `ActionResult<IReadOnlyList<T>>`) | Wrapped returns in `Ok(...)`; conversion not applicable for interface `T` |
| CS0029 Program.cs(77,35) (string → int) | Tuple now carries literal int status codes |
| Docker unavailable in environment | Phase 1 verification adapted to `dotnet build` + `dotnet test` |

### Next
- [ ] `dotnet test StokPlus.slnx --nologo`
- [ ] EF Core migration `InitialCreate` (Infrastructure, startup Api)
- [ ] `deploy/docker-compose.yml` (reference; Docker unavailable to run)
- [ ] Mark Phase 1 complete; proceed to Phase 2
