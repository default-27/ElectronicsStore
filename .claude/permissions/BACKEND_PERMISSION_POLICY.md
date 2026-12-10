# Backend Permission Policy

Applies only to the ASP.NET Core Web API and backend solution under `src/backend`. Load this policy for every task that creates, changes, tests, or reviews backend code or persistence.

## ALLOW

### Read
- Read backend source, tests, project files, approved package references, EF Core configurations, migrations, and backend-owned contracts.
- Read phase specifications, architecture/quality rules, and frontend API contracts needed to implement the selected feature.
- Read placeholder-only `appsettings.example.json` and other explicitly non-secret configuration templates.

### Edit
- Create, edit, rename, and delete backend source, module code, tests, EF Core configurations, and backend-owned project files within `src/backend`.
- Add or update migrations only when explicitly authorized by the selected phase; migration execution is covered by ASK.
- Edit `appsettings.json` only for non-secret defaults and `appsettings.example.json` only for placeholder keys/values.
- Run local `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`, and existing non-destructive project scripts.
- Run the API locally and run PostgreSQL integration tests against a dedicated disposable test database configured for testing.
- Run MassTransit In-Memory tests. The in-memory transport is the current learning transport; do not treat it as proof of durable broker behavior.
- Run read-only Git inspection (`git status`, `git diff`, `git log`, `git show`).

### Development behavior
- Follow the selected module's Clean Architecture boundaries and SOLID rules.
- Use ASP.NET Core built-in Authentication, Authorization, and Rate Limiting with custom Accounts persistence. Do not use ASP.NET Core Identity.
- Use EF Core/Npgsql and module-owned schemas/DbContexts/migrations.
- Use MassTransit 8.5.12 and its EF Core Bus Outbox/Consumer Outbox/Inbox. Do not implement custom outbox/inbox/dispatcher/retry/scheduler systems.
- Use Resend only through the Notifications email abstraction and sandbox configuration described by the phase.

## ASK

Obtain explicit approval before:
- Reading or editing frontend source, frontend package manifests, styles, or frontend-owned configuration.
- Changing cross-module contracts, message schemas, shared interfaces, public events, or module ownership boundaries.
- Adding, removing, or upgrading NuGet packages; changing .NET, EF Core, Npgsql, PostgreSQL, MassTransit, or other technology versions.
- Adding a payment provider, database provider, authentication handler/credential transport, storage vendor, distributed cache, broker plugin, scheduler, or any unselected infrastructure.
- Running `dotnet restore` if it requires network/package-source access, or executing package install scripts.
- Creating/removing migrations, running `dotnet ef database update`, applying SQL to a persistent local database, seeding persistent data, or changing a database schema/role/grant. Show the migration or SQL plan first.
- Running Docker/Compose, starting/stopping persistent services, binding new ports, accessing local network services not already configured, or opening network access.
- Reading/modifying User Secrets, adding a secret, editing deployment secrets, changing CORS trusted origins, forwarded-header trust, TLS, signing keys, or authentication/authorization/rate-limit policies.
- Sending real Resend messages. Sandbox sends also require approval and must use the configured sandbox recipient; never send to customer addresses in sandbox mode.
- Calling any payment API, creating a payment intent, authorizing/capturing/voiding a payment, registering a webhook, or testing against a live provider.
- Changing financial rules, reservation/payment state transitions, retry counts, concurrency strategy, stock protection, account/session revocation, audit retention, or other approved business invariants.
- Editing root-level project files, shared architecture/quality documents, CI/CD, Docker, deployment, permission policies, or files outside `src/backend`.
- Creating commits, pushing branches, rebasing, merging, or opening/updating remote pull requests.

## DENY

Never:
- Read, print, copy, transmit, or modify real secret files or stores: `.env`, `.env.local`, `.env.*.local`, `appsettings.Development.json`, production appsettings, `secrets.json`, .NET User Secrets contents, credentials, tokens, API keys, database passwords, webhook secrets, signing keys, certificates/private keys, or provider credential files. Placeholder-only `appsettings.example.json` is allowed.
- Run commands that display secret values, including `dotnet user-secrets list`, dumping environment variables, printing local secret-bearing configuration, or exposing process environments.
- Execute `dotnet ef database drop`, `dropdb`, `DROP DATABASE`, `DROP SCHEMA`, broad `TRUNCATE`, or destructive data-clearing scripts against any persistent database.
- Delete, rewrite, squash, or remove a migration that has been applied to a shared/persistent database. Ask before changing an unapplied migration.
- Query or modify another module's schema directly from the current module's persistence layer; create cross-schema foreign keys/joins, shared DbContexts/entities, or distributed transactions.
- Call payment/email/storage providers while holding a database transaction or lock.
- Treat browser redirects, client-provided values, delayed messages, or unverified webhooks as authoritative payment/business state.
- Release `PAYMENT_PROTECTED` inventory on timeout, logout, account deletion, or process restart while payment outcome is unresolved.
- Fabricate successful payment/capture, bypass provider identity/amount/currency verification, ignore duplicate/conflicting provider events, or suppress reconciliation for unknown outcomes.
- Add ASP.NET Core Identity, `IdentityDbContext`, `UserManager`, `SignInManager`, Identity UI, or Identity-generated tables.
- Add custom messaging/outbox/inbox infrastructure, custom dispatcher/worker, Channel-based event bus, MediatR, or an unapproved scheduler.
- Deploy to production, run production migrations, modify live production data, create paid resources, or change production infrastructure.
- Run destructive shell commands such as `rm -rf`, `git clean -fdx`, `git reset --hard`, `git push --force`, or scripts with equivalent effects.

## Database safety

- Integration tests must use a dedicated disposable test database, never a developer's persistent database or production.
- Before any approved persistent schema/data operation, identify the exact connection target, show the intended changes, and obtain approval.
- Use reviewed forward migrations. Preserve financial/order/payment history and audit records; do not hard-delete retained records.

## Scope rule

If a task cannot be completed within `src/backend`, stop and request approval to expand the scope or load the frontend policy. Do not silently cross the boundary.
