# Phase 00 — Repository and Infrastructure Scaffold

## Objective

Create a buildable ReactJS/ASP.NET Core modular-monolith skeleton and its local development infrastructure. **Do not implement any business feature.** Phase 01 is the first feature implementation phase.

## Prerequisites

None.

## Required Skills

Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`.

## Approved Technology and Repository Boundaries

- Frontend: ReactJS with JavaScript, not TypeScript. Backend: ASP.NET Core Web API/C#. Database: PostgreSQL with EF Core/Npgsql. Messaging: MassTransit 8.5.12 with In-Memory transport. Email configuration: Resend sandbox.
- Use repository roots `src/frontend`, `src/backend`, and `tests`; host the API in `src/backend/OnlineShop.Api`. Include the 11 business modules: Accounts, Catalog, Inventory, Cart, Checkout, Orders, Payments, Promotions, Rewards, Reviews, Notifications. Follow the Clean Architecture skill for module boundaries; do not add a separate Admin module.
- Preserve any existing repository work. Use existing approved toolchains where present. Do not silently select an unapproved frontend build/package tool, .NET target framework, or dependency version; ask before introducing one if the repository does not already establish it.
- Establish only the solution, module composition/registration extension points, API host, frontend application shell, and test-project structure. The API may expose liveness/health and development OpenAPI only. Frontend contains no feature pages or auth UI. Do not add feature endpoints, domain objects, use cases, handlers, consumers, repositories, or business migrations.

## Infrastructure Boundaries

- Establish the API composition root and module registration extension points. Add EF Core/Npgsql integration points, but do not create business DbContexts, entities, schemas, tables, seed data, or migrations. Each feature phase creates its module persistence model and migration when that phase introduces persisted behavior.
- Register the MassTransit In-Memory bus and central host configuration only. Do not create feature message contracts, consumers, receive endpoints, request clients, feature retry/scheduling rules, or Outbox/Inbox tables in this phase. Each participating module configures its own EF Core Bus Outbox/Consumer Outbox/Inbox in its DbContext and migration.
- Add configuration binding/validation extension points without reading secrets from the example template. Do not add feature-specific option classes until their owning phase.
- Add ASP.NET Core Authentication, Authorization, and Rate Limiting middleware extension points only. Do not add ASP.NET Core Identity, an authentication handler or cookie/bearer/JWT scheme, login endpoints, roles, feature policies, or feature-specific rate thresholds; Accounts defines these in Phase 01 after credential transport approval.
- Do not add Docker/Compose, CI/CD, deployment resources, RabbitMQ, Quartz, or another scheduler unless separately approved. In-Memory messaging is process-local and volatile; it does not prove durable delivery.

## Configuration and Local Development

- Include the package's `appsettings.example.json` at `src/backend/OnlineShop.Api/appsettings.example.json` with placeholders only. It contains the PostgreSQL connection string, frontend base URL, and Resend sandbox settings. ASP.NET Core does not load this example file automatically.
- Keep `appsettings.json` non-secret. Ensure `.gitignore` excludes `appsettings.Development.json`, `.env` files, local secrets, build outputs, `node_modules`, test results, and IDE files; never ignore the example template. Initialize the API `UserSecretsId` after the .NET target is approved. Real values belong in .NET User Secrets or ignored local configuration.
- Do not add payment-provider or RabbitMQ credentials; neither integration is enabled in this phase.
- Permission policies must use the actual roots `src/frontend` and `src/backend`.
- Provide concise local setup/run instructions for the approved SDK/toolchain, PostgreSQL configuration, restore/build commands, and health endpoint. Do not invent unapproved tooling.

## Explicit Exclusions

No business behavior or database objects; no authentication/session behavior; no feature UI; no email sending; no payment or object-storage provider calls; no MassTransit business contracts/consumers/Outbox/Inbox persistence; no RabbitMQ or scheduled jobs; no ASP.NET Core Identity.

## Completion Criteria

The repository builds and starts with the approved toolchain; API exposes only health/liveness and development OpenAPI; frontend starts without feature UI; all module composition points exist with no business implementation; configuration template is valid and placeholder-only; local secrets are excluded from source control; permission policies contain the approved roots; no business schema, migration, endpoint, consumer, or feature behavior was added.

## Handoff

Phase 00 ends when the scaffold is buildable and documented. Phase 01 (Accounts) and Phase 02 (Catalog) begin feature implementation and must reuse the established structure.