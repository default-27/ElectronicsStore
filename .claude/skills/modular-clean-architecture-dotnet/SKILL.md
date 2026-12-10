---
name: modular-clean-architecture-dotnet
description: Apply the project's per-module Clean Architecture, SOLID principles, dependency direction, and modular-monolith boundaries when adding or changing backend features, module contracts, consumers, APIs, or infrastructure.
---

# Modular Clean Architecture for .NET

Use this skill for every implementation phase.

## Module structure

Keep each business module independently maintainable inside the single ASP.NET Core host. Organize its code into these responsibilities; projects or folders may be used consistently with the existing solution:

- **Domain:** entities, value objects, domain services only when needed, state transitions, and invariants. No EF Core, ASP.NET Core, MassTransit, provider, or other-module dependency.
- **Application:** use cases, commands/queries, orchestration, validation, and ports/interfaces required by use cases. Depends on Domain.
- **Infrastructure:** EF Core persistence, repository implementations where useful, MassTransit adapters/consumers, and external-provider adapters. Implements Application ports.
- **Presentation:** module API endpoints/controllers and HTTP request/response mapping. Calls Application; contains no business rules or persistence access.

Dependency direction is inward: Presentation/Infrastructure may depend on Application and Domain; Application may depend on Domain; Domain depends on nothing outside itself. Wire implementations through dependency injection at the composition root.

## Module isolation

- Each module owns its Domain, Application, Infrastructure, public contracts, schema, DbContext, migrations, and writes.
- Other modules may reference only published contracts or explicit application-facing interfaces. Never reference another module's Domain, Infrastructure, EF entity, DbContext, repository, or internal implementation.
- External module identifiers are UUIDs, not cross-schema foreign keys. Do not query or join another module's tables.
- Do not create an Admin module/schema. Put each administrative use case in the module that owns the data.
- Keep transport contracts independent of Domain entities. Do not send EF entities or large object graphs in messages.

## SOLID

- **SRP:** one cohesive reason to change per class/component.
- **OCP:** extend through focused policies/strategies when real variation exists; avoid speculative plugin frameworks.
- **LSP:** implementations honor the abstraction's contract, errors, nullability, and side effects.
- **ISP:** small consumer-specific interfaces; avoid broad interfaces with unused members.
- **DIP:** Application/Domain depend on abstractions, not Infrastructure implementations.

Prefer composition and explicit dependencies. Do not create an interface, repository, factory, service, or abstraction for every class. Introduce one at a real module, persistence, provider, or testing boundary.

## Application patterns

- Put business rules and state transitions in Domain/Application, never in endpoints, consumers, or EF configurations.
- Keep endpoints thin: authenticate/authorize, validate/map input, invoke a use case, map a structured response.
- Keep MassTransit consumers thin: validate/translate the contract, invoke one Application use case, then return.
- Keep provider adapters thin and implement Application-owned interfaces.
- Avoid circular module references. A cross-module workflow is orchestration through public contracts, not direct access to another module's persistence.
- Do not introduce MediatR, a generic repository framework, or another mediator/message bus unless explicitly approved.

## Implementation checklist

1. Identify the owning module and its public contract boundary.
2. Put the invariant/state transition in the Domain/Application layer.
3. Put persistence, transport, and provider details in Infrastructure.
4. Expose only the required API/contract surface.
5. Add tests through the `testing-quality` skill.
6. Check project references for inward-only dependencies and absence of cross-module infrastructure references.
