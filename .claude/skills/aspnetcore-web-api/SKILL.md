---
name: aspnetcore-web-api
description: Implement ASP.NET Core Web API endpoints, dependency injection, request/response contracts, validation, structured errors, and HTTP behavior for this modular .NET application.
---

# ASP.NET Core Web API

Use this skill when creating or changing backend HTTP endpoints, API composition, middleware, dependency injection, or HTTP contracts.

## Project rules

- Use the ASP.NET Core Web API host in C#. Keep the exact target .NET SDK/framework version aligned with the approved solution; do not invent or upgrade it as part of a feature phase.
- Keep HTTP code in the owning module's Presentation boundary. Endpoints/controllers call Application use cases; they do not access DbContexts, repositories, another module's data, or provider SDKs.
- Keep HTTP request/response DTOs separate from Domain entities and MassTransit message contracts.
- Use explicit dependency injection. Register each module's Application and Infrastructure services in the composition root without introducing circular references.
- Follow the endpoint style already selected in the solution. Do not introduce a second style (controllers vs minimal APIs) without a project-wide decision.

## Built-in security middleware

- Register and use ASP.NET Core Authentication, Authorization, and Rate Limiting middleware; follow the authentication handler/credential transport explicitly approved by the Accounts phase.
- Do not add ASP.NET Core Identity or Identity persistence. Accounts is the custom user, role, password, and session owner.
- Use role/policy authorization (`CUSTOMER`, `ADMIN`) and enforce resource ownership in Application use cases. Obtain the current user ID from the authenticated principal.
- Use named rate-limit policies on login, verification, and password-reset routes. Keep persisted account failure/verification limits in Accounts as a separate business control.
- The built-in rate limiter is per process; do not describe it as distributed protection.

## Request handling

- Validate syntax and shape at the API boundary; enforce business rules again in Application/Domain.
- Validate authenticated identity, ownership, and required role/permission on every protected operation. Never trust a customer/user ID supplied by the client when it should come from the authenticated principal.
- Return consistent structured validation, authorization, not-found, conflict, and unexpected-error responses. Do not expose stack traces, SQL/provider errors, credentials, or internal identifiers that should remain private.
- Use asynchronous I/O and propagate `CancellationToken` through database and provider-independent application operations.
- Use pagination defaults and maximums from `AGENTS.md`/the phase. Do not load unbounded collections.
- Treat server state as authoritative. The browser's countdown, price, role, or payment redirect is never proof of business state.
- Preserve API idempotency on operations that create or advance Checkout, Order, PaymentIntent, reservation, coupon/reward hold, or notification state.

## Security integration

- Apply authentication, role authorization, ownership checks, and rate limiting required by the phase. If cookie transport is explicitly selected, configure Secure/HttpOnly/SameSite, credentialed CORS as required, and CSRF protection. Do not assume cookie or bearer transport; follow the approved Accounts session contract.
- Never log access credentials, password material, verification tokens/codes, payment details, or provider secrets.
- Use the `security-configuration` skill for configuration and secret handling.

## Do not add without approval

Do not add MediatR, a validation framework, API versioning package, mapping framework, or additional authentication library simply by preference. Use existing approved dependencies or request a decision if a genuine need exists.
