# Progress Log

## Phase 2 — Auth (COMPLETE 2026-07-21)
- 12/12 auth integration tests passing (full suite: 25/25).
- Bugs found & fixed by the tests:
  1. **Role gate route mismatch** — middleware guarded `/api/catalog` prefix but CatalogController routes are `/api/categories|suppliers|warehouses|products` (`[Route("api")]`); staff could write catalog. Fixed prefixes in Program.cs.
  2. **`/api/auth/me` 401** — .NET 8 maps the `sub` claim to `ClaimTypes.NameIdentifier` (not `Name`, no raw `sub` in principal). Controller now reads `ClaimTypes.NameIdentifier`.
  3. **Racy `UserContext` static** — replaced with `GetCurrentUserQuery(string? Username)`; controller passes `User` claim; Application layer stays ASP.NET-free.
- Test infra: `ApiFactory` (WebApplicationFactory<Program>) + `TestDbContext : StokDbContext` on EF InMemory (Docker unavailable); last-registration-wins override of `AppDbContext`.
- New protected ctor `StokDbContext(DbContextOptions)` to allow test subclassing.

## Phase 1 — Foundation (complete)
- Scaffold, InitialCreate migration, docker-compose, Swagger, /health; 13/13 unit tests.

## Environment notes
- Docker unavailable → InMemory EF for integration tests.
- dotnet-ef pinned 8.0.11 (11.x breaks on net8.0).
- `System.IdentityModel.Tokens.Jwt` / `Microsoft.IdentityModel.JsonWebTokens` packages do NOT flow transitively to compile — avoid `JwtSecurityTokenHandler`/`JsonWebTokenHandler` in test projects.
- planning-with-files hook: after editing task_plan.md, run `sh C:/Users/Cek/.pi/agent/npm/node_modules/planning-with-files/scripts/attest-plan.sh`.
