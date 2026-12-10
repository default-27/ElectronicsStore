# Online Shop — Coding Agent Package

## Implementing a Phase

1. Load `AGENTS.md`, the selected phase file, and every skill listed in that phase's **Required Skills** section.
2. Load `01_SYSTEM_OVERVIEW.md` only when project-wide context is missing. Use `02_SHARED_ARCHITECTURE.md` and `03_SHARED_DATA_AND_QUALITY.md` as targeted lookup references, not mandatory full-context files.
3. Treat prerequisites as implementation dependencies, not a requirement to load every earlier phase file. Prefer implemented public contracts/source code; read a prior phase document only when a required contract is unclear.
4. Invoke required skills by `$skill-name`; if unsupported, read `.agents/skills/<skill-name>/SKILL.md` directly.
5. After a phase is complete, clear its feature context. Load `AGENTS.md`, the next phase, and only that phase's required skills.

## Phase Order and Dependencies

`00 Repository/Infrastructure Scaffold (no feature implementation) → (01 Accounts + 02 Catalog in parallel) → 03 Inventory → 04 Cart/Checkout → 05 Promotions/Rewards → 06 Orders/Payments → 07 Notifications → 08 Reviews → 09 Administration/Release`.

Phase 00 creates only the repository, frontend/backend/module/test skeletons, configuration template, and infrastructure extension points; it must not implement business behavior or business database objects. Phase 01 is the first feature implementation phase. Implement only the selected phase and its approved prerequisites. Do not change completed public contracts or database migrations without an explicit migration plan. Do not add Version 1 scope or unapproved technology.

## Phase File Scope

Phase files contain feature-specific requirements and non-obvious constraints: business rules, data ownership, tables/columns, contracts, state transitions, race conditions, failure recovery, and acceptance criteria. Routine coding steps (ordinary directory/file creation, standard CRUD boilerplate, common DI wiring) are intentionally omitted and should be inferred from the existing solution and required skills. Do not infer or simplify domain invariants.

## Package Layout

- `AGENTS.md`: concise rules applying to all phases.
- `01_SYSTEM_OVERVIEW.md`: product, stack, scope, modules, and external systems.
- `02_SHARED_ARCHITECTURE.md`: cross-module contracts and payment gate reference.
- `03_SHARED_DATA_AND_QUALITY.md`: database ownership, invariants, NFRs, and global test cases.
- `10_...`–`19_...`: feature-specific implementation phases.
- `.agents/skills/`: reusable task workflows for architecture, technologies, external integrations, and testing.
- `.agents/permissions/`: frontend and backend ALLOW/ASK/DENY policies.
- `appsettings.example.json`: committed configuration template with placeholders only.

## Permission Policies

- Frontend-only work: load `.agents/permissions/FRONTEND_PERMISSION_POLICY.md`.
- Backend-only work: load `.agents/permissions/BACKEND_PERMISSION_POLICY.md`.
- Full-stack work: load both.
- These are agent-readable policies. Translate them into the selected agent's native sandbox/permission configuration for technical enforcement.

## Reusable Skills

Load only the skills listed by the selected phase. Skill instructions are stored in `.agents/skills/<skill-name>/SKILL.md`; invoke as `$skill-name` or read the file directly. Skills contain reusable engineering procedures; phase files contain feature-specific requirements and edge cases.

| Skill | Apply to |
|---|---|
| `modular-clean-architecture-dotnet` | Per-module Clean Architecture, SOLID, ownership, dependency direction |
| `aspnetcore-web-api` | ASP.NET Core endpoints, DI, validation, HTTP/security behavior |
| `react-frontend` | React feature UI, API state, errors, accessibility |
| `efcore-postgresql` | EF Core/Npgsql, schemas, migrations, constraints, transactions, locking |
| `masstransit-reliable-messaging` | MassTransit contracts, consumers, Outbox/Inbox, retries, scheduling, transports |
| `testing-quality` | Unit, integration, API, frontend, messaging, failure and concurrency tests |
| `security-configuration` | Authentication, authorization, configuration, secrets, logging |
| `external-provider-integration` | Provider ports, payment/storage integration, idempotency and reconciliation |
| `resend-sandbox-email` | Resend sandbox email implementation (Phase 07) |

## Technology Boundaries

| Technology | Project use | Selection status |
|---|---|---|
| ReactJS | Frontend | Selected; router/state/UI libraries not selected |
| ASP.NET Core / C# | Backend API and application | Selected; exact .NET target not pinned |
| ASP.NET Core security middleware | Authentication, Authorization, Rate Limiting with custom Accounts users/sessions | Selected; no ASP.NET Core Identity; cookie vs bearer transport requires user approval before Phase 01 credential implementation |
| EF Core + Npgsql | Relational persistence | Selected; exact compatible versions not pinned |
| PostgreSQL | Single database with module-owned schemas | Selected; exact version not pinned |
| MassTransit 8.5.12 | In-Memory now; RabbitMQ later | Selected; reassess v8 support/licensing before production after 2026-12-31 |
| Resend .NET SDK | Development sandbox email | Selected; production domain/sender not configured |
| Local/object storage abstraction | Product media | Abstraction selected; production vendor not selected |
| Payment provider | Online payment | Not selected |
| Test runners/tooling | Test suites | Required test layers selected; packages not selected |

Do not introduce unselected libraries, providers, or infrastructure without approval. The approved auth design uses ASP.NET Core middleware with custom Accounts persistence; ASP.NET Core Identity is explicitly excluded. Cookie vs bearer credential transport remains unresolved and must not be guessed.
