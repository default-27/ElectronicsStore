# AGENTS.md — Online Shop Project Guide

> This file is the project's `AGENTS.md`. The docs refer to it by that name; Claude Code loads it from `.claude/CLAUDE.md`.

## What We Are Building

A single-store e-commerce application for physical electronics. It is a modular monolith designed with clear module boundaries so modules can be extracted into services later if justified. Version 1 supports customer accounts, product catalog, inventory, shared cart, checkout, online payments, orders/invoices, promotions/rewards, email notifications, reviews, and administration.

Out of scope for V1: marketplace sellers, cash on delivery, delivery/tracking integration, returns/refunds, pre-orders, multiple currencies/FX, SMS, and NoSQL storage.

## Technology Stack

- **Frontend:** ReactJS with JavaScript (not TypeScript), built with **Vite** and **npm**. Linting: oxlint (Vite template default). Router/state/UI libraries are not selected.
- **Backend:** ASP.NET Core Web API with C# on **.NET 10 (LTS)**; SDK pinned by `global.json` (10.0.x, latestFeature roll-forward).
- **Database:** PostgreSQL, accessed through EF Core **10.0.x** and Npgsql EF Core provider **10.0.x**.
- **Architecture:** Modular monolith; each business module owns its PostgreSQL schema, EF Core DbContext, and migrations. Modules follow Clean Architecture and SOLID.
- **Messaging:** MassTransit 8.5.12 with EF Core Bus Outbox and Consumer Outbox/Inbox. In-Memory is used during the learning/development stage; RabbitMQ is the planned later transport.
- **Email:** Resend .NET SDK, using the Resend sandbox during development.
- **Images:** We use **Unsplash** for images (product and site imagery). Product media still goes through the Catalog storage abstraction / media metadata. If the Unsplash API is used, its access key is a secret (User Secrets, never frontend code or committed files) and Unsplash's attribution and hotlinking guidelines apply.
- **Product media storage:** Storage abstraction; local development storage and a production object-storage provider (not selected yet).
- **Testing:** Backend **xUnit v3** on Microsoft.Testing.Platform (opted in via `global.json`), with `Microsoft.AspNetCore.Mvc.Testing` for API tests. Frontend **Vitest** + **Testing Library** (jsdom). Layers: unit, application, PostgreSQL integration, API, frontend, messaging, failure, and concurrency tests.

All NuGet versions are pinned centrally in `Directory.Packages.props`; adding or changing one requires approval. The payment provider, production object-storage provider, exact PostgreSQL/RabbitMQ versions, and frontend router/state/UI libraries are not selected unless specified in a phase. MassTransit v8 support ends on 2026-12-31; reassess the supported version and licensing before production after that date.

## Repository Map

- `.claude/CLAUDE.md` — this guide (the docs' `AGENTS.md`).
- `.claude/skills/<skill-name>/SKILL.md` — reusable engineering skills (the docs' `.agents/skills`).
- `.claude/permissions/` — `FRONTEND_PERMISSION_POLICY.md`, `BACKEND_PERMISSION_POLICY.md` (the docs' `.agents/permissions`). `docs/README.md` explains how to apply them.
- `.claude/settings.json` — Claude Code native permissions (secret files denied).
- `docs/00_README.md`, `docs/01_SYSTEM_OVERVIEW.md`, `docs/02_SHARED_ARCHITECTURE.md`, `docs/03_SHARED_DATA_AND_QUALITY.md` — project references.
- `docs/phases/10_PHASE_00_...` through `docs/phases/19_PHASE_09_...` — feature implementation phases.
- `global.json`, `Directory.Build.props`, `Directory.Packages.props` — .NET SDK pin, shared build settings (net10.0, nullable, warnings as errors), central package versions.
- `src/frontend` — React application (`src/api/httpClient.js` is the single HTTP boundary).
- `src/backend/OnlineShop.slnx` — backend solution (includes the test projects).
- `src/backend/OnlineShop.Api` — API host and composition root (`Program.cs`, `Platform/ModuleCatalog.cs`, security/health wiring, `appsettings.example.json`).
- `src/backend/BuildingBlocks/OnlineShop.BuildingBlocks.Infrastructure` — cross-cutting extension points: `IModule`, `AddModuleDbContext<T>`, `AddMessaging`, `AddValidatedOptions<T>`, PostgreSQL health check.
- `src/backend/Modules/<Module>/OnlineShop.Modules.<Module>.{Domain,Application,Contracts,Presentation,Infrastructure}` — one set per business module: Accounts, Catalog, Inventory, Cart, Checkout, Orders, Payments, Promotions, Rewards, Reviews, Notifications. Each module's `<Module>Module : IModule` (in Infrastructure) is its composition entry point.
- `tests/OnlineShop.Architecture.Tests` — module structure and dependency-direction rules.
- `tests/OnlineShop.Api.Tests` — API host tests (health, OpenAPI, problem details, startup validation).

Detailed feature requirements belong in the phase files. Reusable technology and engineering procedures belong in the relevant skill files. This guide is only the project overview and local command reference.

## Local Development

Prerequisites: .NET SDK 10.0.x, Node.js with npm, and a local PostgreSQL server (the developer's installed service). Run the backend and frontend in separate terminals.

### Backend (.NET)

From the repository root:

```bash
dotnet restore src/backend/OnlineShop.slnx
dotnet build src/backend/OnlineShop.slnx
dotnet run --project src/backend/OnlineShop.Api          # http://localhost:5080 (https profile: https://localhost:7080)
dotnet test --solution src/backend/OnlineShop.slnx
```

Endpoints available after Phase 00:

- `GET /health/live` — process liveness (no dependencies checked).
- `GET /health/ready` — PostgreSQL and MassTransit bus readiness (503 when the database is unreachable).
- `GET /openapi/v1.json` — OpenAPI document, Development environment only.

Feature APIs are mapped by each module under `/api`.

Migrations are per module, using the repo-local `dotnet-ef` tool (`dotnet tool restore` once):

```bash
dotnet dotnet-ef migrations add <Name> --project src/backend/Modules/Accounts/OnlineShop.Modules.Accounts.Infrastructure --output-dir Persistence/Migrations
dotnet dotnet-ef migrations script --idempotent --project src/backend/Modules/Accounts/OnlineShop.Modules.Accounts.Infrastructure
dotnet dotnet-ef database update --project src/backend/Modules/Accounts/OnlineShop.Modules.Accounts.Infrastructure   # needs approval for persistent databases
```

Integration tests (`tests/OnlineShop.Modules.*.IntegrationTests`) read `ConnectionStrings:DefaultConnection` from the API's User Secrets (or `ONLINESHOP_TEST_DB`), create a disposable `online_shop_test_<guid>` database, migrate it, and drop it afterwards. The database role needs CREATEDB.

### Frontend (React)

```bash
cd src/frontend
npm install
npm run dev     # http://localhost:5173, proxies /api and /health to http://localhost:5080 (override with API_PROXY_TARGET)
npm run build
npm run lint
npm test        # Vitest, single run
```

### Local configuration and secrets

`src/backend/OnlineShop.Api/appsettings.example.json` documents the required configuration keys and placeholder values. ASP.NET Core does not load this example file automatically. `appsettings.json` holds non-secret defaults only. Use .NET User Secrets for local secrets (preferred; the API project already has a `UserSecretsId`) or an ignored `appsettings.Development.json`. Never put real credentials in the example file or commit local secret files.

The API refuses to start if `ConnectionStrings:DefaultConnection` is missing. Set local values:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=online_shop;Username=<db-user>;Password=<db-password>" --project src/backend/OnlineShop.Api
dotnet user-secrets set "Resend:ApiToken" "<resend-api-token>" --project src/backend/OnlineShop.Api
dotnet user-secrets set "Accounts:ChallengeHmacKey" "<32+ random characters>" --project src/backend/OnlineShop.Api
```

Resend is configured for sandbox use in development. In Phase 01 the actual Resend SDK call in `ResendSandboxEmailSender` is a commented-out placeholder, so no email is sent yet. The sender and sandbox recipient are described in `appsettings.example.json`; real customer email delivery requires a verified sending domain and an explicit configuration change.

## Documentation Entry Point

Use `docs/00_README.md` to identify the implementation order and the skills required by each phase. Consult the selected phase for its feature requirements and the relevant skills for reusable implementation guidance. Do not copy detailed feature rules into this overview.
