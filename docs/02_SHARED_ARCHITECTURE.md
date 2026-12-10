# Shared Architecture Reference

## Runtime and Module Boundaries
- One ASP.NET Core host and one React application; modular monolith in V1, designed for future service extraction.
- One PostgreSQL schema, EF Core DbContext, and migration stream per business module: Accounts, Catalog, Inventory, Cart, Checkout, Orders, Payments, Promotions, Rewards, Reviews, Notifications.
- No Admin business module/schema. Administrative use cases live in the data-owning module.
- No cross-schema FKs/joins, shared EF entities/DbContexts, direct persistence access, or distributed DB transactions. Use public module contracts/interfaces or MassTransit.

## Messaging Decisions
- MassTransit **8.5.12**; In-Memory for learning/tests; RabbitMQ is the later production transport. See `$masstransit-reliable-messaging` for Outbox/Inbox, retry, consumer, scheduling, and transport rules.
- Use EF Core Bus Outbox for application writes that publish messages; use Consumer Outbox/Inbox for consumer state changes and follow-up messages/duplicate detection.
- Use `IRequestClient<T>` where the caller requires an immediate result. Persist caller intent first; receiver commits before responding; caller persists response afterward. A timeout is unknown; retry/query with the same key.
- Independent event consumers run independently. Publish is not a completion barrier and global ordering is not assumed.

## Cross-Module Business Contracts
| Contract | Publisher → Consumer(s) |
|---|---|
| `PaymentCaptured` | Payments → Orders, Inventory |
| `OrderCompleted` | Orders → Checkout, Promotions, Rewards, Notifications |
| `PaymentTerminalFailure` | Payments → Orders |
| `OrderCancelled` | Orders → Checkout, Inventory, Promotions, Rewards |
| `CheckoutConfirmationAborted` | Checkout → Inventory, Promotions, Rewards; only before Order/PaymentIntent/provider operation exists |
| `ReservationExpired` | Inventory → Checkout |
| `StockAvailabilityIncreased` | Inventory → Notifications |
| `ActivatePaymentIntent` / `PaymentIntentActivated` | Checkout ↔ Payments |

## Payment Gate
Before any provider operation: Checkout is confirmed; Inventory has committed `PAYMENT_PROTECTED`; selected coupon/reward holds are committed; one pending Order and one `AWAITING_ACTIVATION` PaymentIntent exist; matching CheckoutId/OrderId/PaymentIntentId bindings are committed in Inventory and Orders; Payments has activated the Intent; Checkout has recorded `READY_FOR_PAYMENT`. No Pay action is accepted earlier.

Payments verifies authoritative authorization before capture. Confirmed capture and `PaymentCaptured` are persisted atomically through Payments Bus Outbox. Orders completes the Order/Invoice independently of Inventory; Inventory remains protective until its own capture-consumption transaction completes. Payments never releases Inventory directly. Terminal non-capture: Payments → `PaymentTerminalFailure` → Orders publishes `OrderCancelled` → Inventory releases only after exact ID validation. Unknown/pending outcomes remain protected.

## Scheduled Work
Use MassTransit scheduling for one-time deadlines and recovery only. No Quartz, standalone scheduler, `scheduling` schema, or custom scheduler tables. In-Memory scheduling is volatile; RabbitMQ delayed delivery must be selected and tested before production.

## API Security
- ASP.NET Core built-in Authentication, Authorization, and Rate Limiting middleware; custom Accounts tables and session lifecycle. No ASP.NET Core Identity or Identity persistence.
- Accounts supplies user/session/role claims. Every request validates the current session; the owning module enforces resource ownership. Use `CUSTOMER`/`ADMIN` authorization policies.
- Named middleware policies protect login/verification/reset endpoints; Accounts database counters enforce five failed logins per account per 15 minutes. Built-in in-process limits are not distributed.
- Short-lived credential handler/transport (cookie vs bearer) remains unselected; do not assume one before Phase 01 implementation.
