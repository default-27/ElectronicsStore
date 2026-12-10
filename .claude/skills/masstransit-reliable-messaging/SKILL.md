---
name: masstransit-reliable-messaging
description: Implement MassTransit commands, events, consumers, request/response, EF Core Bus Outbox and Consumer Outbox/Inbox, retries, error handling, and scheduled messages in this project.
---

# MassTransit Reliable Messaging

Use this skill whenever a phase uses cross-module messaging, consumers, request/response, Outbox/Inbox, or scheduled messages.

## Approved packages and transport

- Pin `MassTransit`, `MassTransit.EntityFrameworkCore`, `MassTransit.TestFramework`, and any later `MassTransit.RabbitMQ` package to **8.5.12** through `Directory.Packages.props`.
- MassTransit v8 is the selected free Apache-2.0 line. Its support end date is 2026-12-31; reassess before production after that date. Do not silently move to v9 or a paid feature set.
- Use In-Memory for local learning and tests only. It is process-local and volatile; queued/scheduled messages may be lost on process shutdown.
- RabbitMQ is the later production transport. Add its package/configuration only when the transport migration is approved and verify durable broker topology and delayed delivery with the selected compatible implementation.

## Contracts and communication

- Use `IConsumer<T>` for message consumers and separate endpoints for independent module reactions.
- Use commands for requested work and events for facts that have already occurred. Contracts are transport-independent, versioned, and contain stable business IDs plus only necessary immutable snapshots. Never send EF entities, secrets, or large object graphs.
- Use `IRequestClient<T>` only when the caller requires an immediate result (for example, checkout stock/discount reservation requests). Persist caller intent before sending; receiver commits its module transaction before replying; caller stores the result afterward.
- Never hold a DB transaction/row lock while awaiting request/response. A timeout is an unknown outcome; retry/query using the same stable business key.
- A Publish is not a consumer-completion barrier. Do not assume subscribers have completed when Publish returns or impose global message ordering.

## EF Core Outbox/Inbox

- Use MassTransit EF Core Bus Outbox when an API/Application transaction changes module data and emits a message; business changes and outgoing message persistence must share that module transaction.
- Use Consumer Outbox/Inbox for consumers that persist module state and publish follow-up messages or require MassTransit duplicate detection.
- Map a distinct MassTransit persistence table set in `messaging` for each participating DbContext. Use the configured typed `IScopedBusOutbox<TDbContext>` when multiple Bus Outboxes exist.
- MassTransit persistence is infrastructure state, not a replacement for business operation records/idempotency keys.
- Never implement custom outboxes/inboxes, dispatchers, event registries, queues, leases, heartbeat/bitmask acknowledgement, or retry workers.

## Reliability policy

- Treat delivery as at-least-once. Consumers and commands must be business-idempotent using stable keys and unique constraints.
- Configure three automatic processing attempts total per failed message, including the initial attempt. Use immediate retry only for brief transient failures and delayed redelivery for longer transient failures. Do not retry permanent validation/business rejections.
- Exhausted RabbitMQ messages go to the error queue for operator inspection/replay. Bound endpoint concurrency; no global ordering is assumed.
- MassTransit Inbox duplicate detection does not replace domain/business idempotency keys.

## Scheduling

- Use MassTransit scheduled/delayed messages for one-time business deadlines and recovery signals. Do not add Quartz, a separate scheduler, or custom scheduling tables.
- A scheduled message is only a wake-up signal. Its consumer reloads the owning module's authoritative row, checks state/deadline under the required lock, and treats stale/duplicate schedules as no-ops.
- In-Memory scheduling is volatile. Before RabbitMQ production, verify the supported delayed-delivery mechanism, broker restart behavior, message delivery after due time, and reschedule/cancellation semantics against the pinned versions.

## Tests

Use MassTransit Test Harness for consumer/contract behavior where appropriate, and PostgreSQL integration tests for Outbox/Inbox atomicity, duplicate handling, and module database effects. Separately test In-Memory behavior and RabbitMQ durability; one does not prove the other.
