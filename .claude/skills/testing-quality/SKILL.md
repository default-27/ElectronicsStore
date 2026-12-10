---
name: testing-quality
description: Plan and implement unit, PostgreSQL integration, ASP.NET API, React UI, MassTransit consumer, failure-injection, and concurrency tests for each feature phase.
---

# Testing and Quality Gates

Use this skill in every implementation phase. The selected phase supplies its feature-specific scenarios and requirement IDs; this skill supplies the test method and minimum coverage.

## Test layers

1. **Domain/unit:** value objects, business calculations, state transitions, validation policies, invariants, and boundary cases without a database.
2. **Application/use-case:** orchestration, authorization policy decisions, contract handling, idempotency decisions, and failures at module/provider boundaries using controlled fakes.
3. **PostgreSQL integration:** run against PostgreSQL, not EF Core InMemory, for constraints, migrations, indexes, JSONB, transactions, generated columns, partial uniqueness, row locks, and concurrency.
4. **ASP.NET API:** endpoint validation, authentication, authorization, ownership, structured errors, pagination, and response behavior.
5. **MassTransit:** consumers, contract mapping, request/response, duplicate messages, retries, error behavior, Outbox/Inbox, and scheduled wake-up behavior.
6. **React UI:** rendering, form validation, loading/empty/error/conflict states, duplicate-submit behavior, and server reconciliation.
7. **End-to-end:** complete workflows only where the phase dependencies are implemented; use fakes for unselected external providers.

## Required methods

- Derive tests from every phase requirement ID, business invariant, state transition, and failure/edge case. Include positive, negative, boundary, duplicate, timeout, retry, and concurrency cases where applicable.
- Use isolated test data and deterministic clocks/IDs where deadlines or ordering matter. Do not rely on arbitrary sleeps to prove race behavior.
- For concurrency, use independent DbContexts/connections and competing operations against PostgreSQL. Assert the invariant after both operations finish, not merely returned status codes.
- Use unique test databases/schemas or reliable transaction isolation/cleanup so tests cannot leak state between cases.
- Inject provider failures before call, after remote success but before local persistence, timeouts, duplicate callbacks, and contradictory callbacks where the feature requires them.
- Test idempotent replay with the same business key and reject reuse of the key with different request content.
- Test MassTransit In-Memory for logic only. Test RabbitMQ separately before claiming durable delivery, scheduler recovery, broker restart handling, or error-queue behavior.
- Never mark a phase complete with skipped critical concurrency/recovery tests. Document an unavoidable environment limitation explicitly rather than replacing the test with an unreliable mock.

## Tooling boundary

The project has not selected exact .NET or frontend test-runner packages in the system specification. Inspect the solution and use its approved test frameworks. Do not add xUnit/NUnit/MSTest, Playwright/Vitest/Jest, Testcontainers, or other test infrastructure by assumption; propose a choice if none exists.

## Phase completion

A phase is complete only when its feature acceptance criteria, persistence constraints, authorization, failure handling, and relevant test suite pass. Record any unavailable integration test as an explicit release blocker/open item.
