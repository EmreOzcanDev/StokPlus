# Testing & Coverage — StokPlus

## Test structure

| Project | Kind | Purpose |
|---|---|---|
| `tests/StokPlus.UnitTests` | xUnit | Handler/domain/service unit tests. In-memory EF Core (`TestDb.Create()`), NSubstitute for abstractions. 83 tests. |
| `tests/StokPlus.IntegrationTests` | xUnit + `WebApplicationFactory` | Full HTTP pipeline against the real `Program.cs` (EF InMemory override of `AppDbContext`): auth, catalog, stock, orders, users, reports. 49 tests. |

- Unit tests live under `tests/StokPlus.UnitTests/Application/` (per aggregate) and `tests/StokPlus.UnitTests/Infrastructure/` (DbSeeder, DesignTimeDbContextFactory, DI extensions, PasswordHasher).
- Integration tests live under `tests/StokPlus.IntegrationTests/<Area>/` (Auth, Catalog, Stock, Orders, Users, Reports) sharing `ApiFactory.cs` (host builder + per-class InMemory database).
- Total: **132 tests** (83 unit + 49 integration).

## Running the tests

```bash
# All tests
dotnet test StokPlus.slnx --nologo

# One project
dotnet test tests/StokPlus.UnitTests --nologo
dotnet test tests/StokPlus.IntegrationTests --nologo

# Filter by name
dotnet test StokPlus.slnx --nologo --filter FullyQualifiedName~Auth
```

## Collecting coverage

Each project references `coverlet.msbuild`. Collect Cobertura per suite (use absolute output paths — coverlet resolves relative paths against the project directory):

```bash
dotnet test tests/StokPlus.UnitTests --nologo \
  -p:CollectCoverage=true -p:CoverletOutputFormat=cobertura \
  -p:CoverletOutput="C:/path/to/tests/coverage/unit.cobertura.xml"

dotnet test tests/StokPlus.IntegrationTests --nologo \
  -p:CollectCoverage=true -p:CoverletOutputFormat=cobertura \
  -p:CoverletOutput="C:/path/to/tests/coverage/integration.cobertura.xml"
```

## Merged coverage report

```bash
node tools/per-file-merged-coverage.js tests/coverage/unit.cobertura.xml tests/coverage/integration.cobertura.xml
```

Options:
- `--assembly=NAME` — report one assembly (path-segment match, e.g. `Infrastructure`).
- `--exclude=PATTERN` — skip files whose path contains PATTERN (e.g. `Migrations`).
- `--check=NN` — CI gate: exit 1 if merged coverage < NN%.

Merge rules: lines keyed by (filename, line number); each line counted once; covered if hits > 0 in **any** suite.

## Coverage results (verified 2026-07-23, 129/129 tests passing)

### Scoped (excludes generated EF migration code) — the 80% target metric

| Assembly | Lines | Coverage |
|---|---|---|
| Application | 552/558 | 98.9% |
| Infrastructure | 214/217 | 98.6% |
| Domain | 128/147 | 87.1% |
| Api | 181/208 | 87.0% |
| **Total** | **1075/1130** | **95.1%** |

### Raw (includes generated migrations)

| Assembly | Lines | Coverage |
|---|---|---|
| Application | 552/558 | 98.9% |
| Infrastructure | 214/1367 | 15.7% |
| Domain | 128/147 | 87.1% |
| Api | 181/208 | 87.0% |
| **Total** | **1075/2280** | **47.1%** |

### Exclusions

`src/StokPlus.Infrastructure/Migrations/` (1,150 source lines) is **generated EF Core code**:
- `20261114113523_InitialCreate.cs` — generated migration up/down
- `20261114113523_InitialCreate.Designer.cs` — generated designer
- `StokDbContextModelSnapshot.cs` — generated model snapshot

It is excluded from the 80% target via `--exclude=Migrations` (merge script) and `-p:ExcludeByFile="**/Migrations/**"` (coverlet gate). The raw number is reported above for transparency; the requirement is met on the scoped metric: **95.1% ≥ 80%**, and every assembly is ≥ 87.0%.

## Coverage gate (CI)

`azure-pipelines.yml` gates twice with coverlet: unit tests alone (94.1%), then integration tests merged into the unit results with `MergeWith` (95.2%). Both require ≥ 80% total line coverage:

```bash
dotnet test tests/StokPlus.UnitTests -p:CollectCoverage=true \
  -p:CoverletOutputFormat=json%2ccobertura -p:CoverletOutput=$PWD/tests/coverage/unit/ \
  -p:Threshold=80 -p:ThresholdType=line -p:ThresholdStat=total -p:ExcludeByFile="**/Migrations/**"
dotnet test tests/StokPlus.IntegrationTests -p:CollectCoverage=true \
  -p:MergeWith=$PWD/tests/coverage/unit/coverage.json -p:CoverletOutput=$PWD/tests/coverage/merged/ \
  -p:CoverletOutputFormat=cobertura \
  -p:Threshold=80 -p:ThresholdType=line -p:ThresholdStat=total -p:ExcludeByFile="**/Migrations/**"
```

`ThresholdType` only accepts `line`, `branch` or `method`; an earlier `ThresholdType=minimum` was silently ignored, so that gate never failed (verified: a 99% threshold still passed). With the settings above, a 99% threshold fails the build.

The per-file breakdown script gives the same merged figure:

```bash
node tools/per-file-merged-coverage.js tests/coverage/*.cobertura.xml \
  --exclude=Migrations --check=80
```

## Notes

- Integration tests use EF InMemory (Docker/SQL Server unavailable in the dev environment). `TestDbContext : StokDbContext` overrides `AppDbContext` by last-registration-wins.
- `OptimizedSalesReportHandler` groups `OrderItems` by `ProductId` server-side; that form translates on both SQL Server and the InMemory provider.
- `ApiFactory` sets `Database:MigrateOnStartup=false` so booting `Program.cs` in tests never migrates or seeds a real SQL Server.
- Role gate: catalog/stock/customer writes and reports require Manager+, users and register require Admin; orders need any authenticated role; integration fixtures seed an `Admin` user. Policies (`ManagerOrAbove`, `AdminOnly`) live in `src/StokPlus.Api/Authorization/Policies.cs`; a fallback policy requires authentication everywhere else.
