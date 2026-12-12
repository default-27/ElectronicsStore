# Verification reference

## Red flags in a test diff

Treat each as **weakening unless the requested change explicitly justifies it**. The audit script finds most mechanically; read the diff for the rest.

| Red flag | Examples | Acceptable only when |
|---|---|---|
| Deleted test | removed `[Fact]`/`[Theory]` method, removed `it(...)`/`test(...)` | the feature it covered was removed on request |
| Skipped / focused test | `[Fact(Skip = ...)]`, `Skip =`, `it.skip`, `describe.skip`, `xit`, `it.only`, `test.todo` | never in a finished change (`.only` silently skips everything else) |
| Fewer assertions | removed `Assert.*`, `expect(...)`, `toHaveBeenCalled*` lines without equivalent replacements | the asserted behavior changed and new assertions cover the new behavior |
| Looser assertions | `Equal` → `NotNull`/`True(x != null)`; `toBe(x)` → `toBeTruthy()`/`toBeDefined()`; exact count → `toBeGreaterThan(0)`; specific status → "is not 500"; `toThrow(Specific)` → `toThrow()` | the contract really became less specific |
| Changed expected values | expected constants edited to match new output | the requested behavior change produced exactly that new value — state it |
| Swallowed failures | new `try/catch` around act/assert, `catch {}` in tests, `.catch(() => {})` | never |
| Mocks replacing the thing under test | mocking the class/module the test is meant to exercise | never |
| Timing hacks | added sleeps, raised timeouts, retries around flaky assertions | a documented async boundary, with a bounded wait |
| Weakened gates | `NoWarn`, `#pragma warning disable`, `TreatWarningsAsErrors=false`, lint rule disabled, `// oxlint-disable`, `eslint-disable`, coverage/threshold lowered, test project removed from `OnlineShop.slnx` | explicitly approved by the user |
| Infrastructure drift | integration tests pointed at a persistent DB, `DisableTestParallelization` removed to hide races | never |

Also check production-code diffs for "test-only" branches (`if (env.IsEnvironment("Testing"))` bypassing logic, magic values only tests use).

## Project gates (what `scripts/check.sh` runs)

| Area | Command | Pass means |
|---|---|---|
| Backend build | `dotnet build src/backend/OnlineShop.slnx` | `0 Warning(s)` and `0 Error(s)` (warnings are errors via `Directory.Build.props`) |
| Backend tests | `dotnet test --solution src/backend/OnlineShop.slnx` | `failed: 0`; note `total`/`succeeded`/`skipped`. Includes architecture, unit, API and PostgreSQL integration tests |
| Frontend lint | `npm run lint` (in `src/frontend`) | no errors **and no warnings** |
| Frontend tests | `npm test` | all files and tests passed |
| Frontend build | `npm run build` | `built in` with no errors |

Compare test totals with the previous run when known: a drop in `total` with no deleted feature is a red flag.

## Report template

```
Verification: PASS | FAIL | PARTIAL (not all gates ran)

Change scope: <files/areas from git diff --stat>
Test diff audit: <no test files changed | N test files changed: justified because … | weakening found: …>

Gates
- Backend build: <0 warnings, 0 errors | not run (reason)>
- Backend tests: <total X, failed 0, skipped Y>
- Frontend lint: <clean | N warnings>
- Frontend tests: <files X passed, tests Y passed>
- Frontend build: <built | error>

Not verified: <anything not run and why, e.g. visual check, DB unavailable>
```

## Troubleshooting gate failures

- **`CS0579 Duplicate '...Attribute'` in a project that built before:** a stray `obj/` folder inside a project subfolder (e.g. `Security/obj/`, typically created by an editor/language server building from that folder) is being compiled. Find with `find src tests -type d -name obj` and remove only the nested one; it is ignored build output, not source.
- **Never pipe a build into `grep -q`** (or anything that exits early): the build may keep running in the background and race the next build over `obj/` files. Capture the output, then inspect it (as `check.sh` does).
- **Integration tests fail to connect:** PostgreSQL is down or User Secrets are missing; report backend tests as *not verified*, do not skip or exclude the integration project.
