# Frontend Permission Policy

Applies only to the ReactJS frontend under `src/frontend`. Load this policy for every task that creates, changes, tests, or reviews frontend code.

## ALLOW

### Read
- Read frontend source, tests, static assets, package manifests, and the frontend lockfile.
- Read API contracts and shared project documentation needed to implement the selected phase.
- Read placeholder-only examples such as `.env.example` and generated API contract files.

### Edit
- Create, edit, rename, and delete frontend source, components, hooks, pages, styles, frontend tests, and frontend-owned configuration within `src/frontend`.
- Edit frontend package manifests and lockfiles only when the selected phase and approved dependencies require it; see ASK for new dependencies or version changes.
- Edit frontend tests and test fixtures.
- Run existing frontend scripts for development, linting, testing, and production builds using the package manager identified by the existing lockfile.
- Run read-only Git inspection (`git status`, `git diff`, `git log`, `git show`).

### Development behavior
- Use JavaScript, not TypeScript, unless the user explicitly changes the project decision.
- Use existing React libraries and patterns. Do not introduce a router, state library, UI framework, form library, or HTTP client without approval.
- Keep API calls behind the existing frontend API/service layer and follow the current backend contracts.

## ASK

Obtain explicit approval before:
- Reading or editing backend implementation files, database migrations, backend configuration, or backend-owned contracts.
- Changing an API request/response contract, endpoint route, authentication flow, authorization behavior, rate-limit behavior, or security-sensitive frontend behavior.
- Adding, removing, or upgrading npm dependencies; changing package manager; regenerating or materially changing the lockfile; running install scripts that execute third-party code.
- Adding a new frontend framework, router, state manager, UI component system, CSS framework, build tool, test runner, browser automation tool, or telemetry/analytics package.
- Accessing the public network, downloading external assets, calling a live API, or using an external service.
- Sending any email through Resend (even sandbox test sends) or interacting with a payment provider.
- Modifying root-level files, shared architecture/quality documents, CI workflows, Docker files, deployment files, or permission policies.
- Deleting or replacing existing source files, changing generated API clients/contracts, or making broad refactors outside the selected feature.
- Creating commits, pushing branches, rebasing, merging, or opening/updating remote pull requests.

## DENY

Never:
- Read, print, copy, transmit, or modify real secrets or local secret files, including `.env`, `.env.local`, `.env.development`, `.env.production`, `.env.*.local`, local credential JSON, certificates/private keys, or files containing actual tokens/passwords. Placeholder-only `.env.example` is allowed.
- Read or modify backend secrets/configuration such as `appsettings.Development.json`, .NET User Secrets stores, production configuration, or provider credentials.
- Modify `src/backend` or another module's persistence/domain code under this frontend policy. Use ASK for coordinated cross-layer work.
- Manually edit generated output, dependency directories, caches, coverage reports, or build artifacts (for example `node_modules/`, `dist/`, `build/`, `coverage/`, `.next/`). Build tools may create these as part of approved scripts.
- Hard-code credentials, privileged roles, prices, discounts, stock quantities, payment success, or ownership decisions as trusted client-side values.
- Store payment credentials, session secrets, verification secrets, or private API keys in frontend code or public environment variables. Anything bundled into a browser application is public.
- Disable authentication/authorization checks, bypass server-side validation, or treat UI hiding as access control.
- Run destructive commands such as `rm -rf`, `git clean -fdx`, `git reset --hard`, or force-push commands.
- Deploy to production, alter live data, create paid resources, or interact with production accounts/services.

## Scope rule

If a task cannot be completed within `src/frontend`, stop and request approval to expand the scope or load the backend policy. Do not silently cross the boundary.
