# Phase 03 — Inventory and Stock Reservations

## Objective

Implement variant stock balances, reservations, reservation items, stock movements, stock adjustments, reservation blocking, and back-in-stock availability events.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`.

## Prerequisites

Phase 00 Platform Foundation and Phase 02 Catalog.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Inventory | `inventory` / `InventoryDbContext` |

## Approved Business Rules

## 1.11 Inventory and reservation rules

- Inventory is owned by the Inventory module, not Catalog.
- Per-variant invariant: `AvailableQuantity = PhysicalQuantity - ReservedQuantity`; `PhysicalQuantity >= ReservedQuantity >= 0`.
- Available quantity is derived, not an independently editable source of truth.
- Cart never reserves stock. A reservation starts only when Proceed to Checkout succeeds.
- Normal reservation lifetime is five minutes, fixed and non-sliding. Editing checkout, refreshing authentication, and passive activity do not reset the deadline.
- Maximum quantity per variant per checkout: five units by default; Catalog stores a configurable `max_per_checkout_quantity` per variant, initially 5. Checkout validates it before asking Inventory to reserve.
- Pre-confirm edits atomically reserve added quantities and release reduced/removed quantities while preserving the original deadline.
- The server/database is authoritative for reservation expiry; a frontend countdown is display-only.
- Reservation creation must be atomic under concurrency; competing checkouts cannot oversell.
- Pending and payment-protected reservations count toward ReservedQuantity.
- After Confirm, the reservation becomes payment-protected until payment outcome is resolved and Inventory has committed the successful stock consumption or permitted release.
- On authoritative payment capture, Inventory decreases physical stock, releases the matching reservation, and records an inventory movement in one Inventory transaction.
- Payment failure does not decrement physical stock. The PaymentIntent payment window starts only after Checkout has committed `CONFIRMED` and all Order/Inventory bindings, then Payments activates the Intent. A definitive customer-side failure does not extend the window; a retryable provider/system failure may extend it by five minutes, up to 30 minutes from activation. Initial payment window is 10 minutes from activation. These defaults are configurable.
- Unknown, authorization-pending, capture-pending, or void-pending outcomes keep the reservation payment-protected even after the operational deadline; reconciliation/manual resolution is required before release. The deadline triggers escalation, not automatic release.
- Admin stock adjustment is not allowed while reservations exist. Enable a soft reservation block, stop new reservations, wait for existing reservations to resolve, recheck transactionally, then adjust physical stock and record reason/actor.
- Soft reservation block prevents new reservations but does not invalidate existing reservations. Hard product/variant deactivation before Confirm blocks the purchase. After Confirm has successfully protected the reservation, later catalog deactivation does not retroactively invalidate the locked purchase; emergency recall/stop-sale after Confirm is outside version 1.

## 1.18 Inventory history and administration

- Record every inventory adjustment/movement with a reason and responsible actor (for example, received, damaged, sold, correction).
- Revenue/earnings reports use completed order/payment data; inventory movement history describes stock movement.
- Product/category management belongs to Catalog; stock adjustment/history belongs to Inventory; customer management belongs to Accounts; review moderation belongs to Reviews; order management belongs to Orders.

## Use Cases and Workflows

## Inventory Reservation Contract

- `ReserveStock` receives a stable `CheckoutId`, `reservation_version`, canonical request hash, and complete variant/quantity set. Inventory reserves every line or none; competing requests for the last units serialize safely.
- A retry with the same CheckoutId/version/hash returns the same reservation and original deadline. A conflicting request at the same version or an older version is rejected. A cancellation tombstone prevents a delayed request from reserving stock after cancellation.
- Inventory computes the five-minute deadline using its database clock in the reservation transaction, persists the expiry schedule through its Bus Outbox, and returns the deadline to Checkout as a non-authoritative mirror. Edits never reset the deadline.
- Expiry and protection lock the same reservation row. Expiry releases only an `ACTIVE` reservation at/after the authoritative deadline; protection succeeds only while it is active and unexpired. If expiry wins, Confirm fails before provider I/O; if protection wins, expiry is a no-op.
- Scheduled messages are wake-up signals only. The handler reloads current reservation state/deadline before changing stock.

## Reservation Blocking and Stock Adjustment

- A soft reservation block prevents new reservations but does not invalidate existing active or payment-protected reservations. To adjust physical stock: enable the block, wait until `reserved_quantity = 0`, lock and recheck the balance in the adjustment transaction, update physical quantity, record the movement with actor/reason, and remove the block as appropriate. Never set physical quantity below reserved quantity.
- Audit every block/unblock action. `inventory_movements` records physical quantity changes only, not zero-quantity block events. Administrators cannot forcibly release payment-protected reservations.
- Product/Variant purchase eligibility belongs to Catalog. Checkout performs the Catalog eligibility read before asking Inventory to protect a reservation (see Phase 02 and Phase 04).

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-INV-001` | Physical Stock |
| `FR-INV-002` | Reserved Stock |
| `FR-INV-003` | Available Stock |
| `FR-INV-004` | Non-Negative Available Stock |
| `FR-INV-005` | Reserve at Checkout |
| `FR-INV-006` | Reservation TTL |
| `FR-INV-007` | Release Expired Reservation |
| `FR-INV-008` | Payment Protection |
| `FR-INV-009` | Decrease Physical Stock After Payment |
| `FR-INV-010` | Release Successful Reservation |
| `FR-INV-011` | Failed Payment Reservation |
| `FR-INV-012` | Concurrent Reservation Safety |
| `FR-INV-013` | Inventory Adjustment |
| `FR-INV-013A` | Soft Block for New Reservations |
| `FR-INV-014` | Physical Stock Cannot Drop Below Reserved |
| `FR-INV-015` | Inventory History |
| `FR-INV-016` | Maximum Purchase Quantity |

## Database Design

## 5.6 Inventory schema

Inventory owns stock quantities and reservations. `variant_id` and `checkout_id` are external Catalog/Checkout IDs, not cross-schema FKs.

### `inventory.inventory_balances`

One row per Catalog Variant. Catalog's variant-created event normally creates it with zero physical and reserved stock. `ReserveStock` also performs `INSERT ... ON CONFLICT DO NOTHING` for a valid Catalog Variant before locking the row, so event-delivery delay cannot make a legitimate first reservation fail. Checkout validates the Catalog Variant before sending this internal command.

| Column | Type | Rules |
|---|---|---|
| `variant_id` | uuid | PK; external Catalog Variant ID |
| `physical_quantity` | integer | Required, default 0, >= 0 |
| `reserved_quantity` | integer | Required, default 0, >= 0 and <= physical quantity |
| `available_quantity` | integer | Generated stored column: `physical_quantity - reserved_quantity`; never set by application code |
| `new_reservations_blocked` | boolean | Required, default false |
| `block_reason` | varchar(300) | Required when blocked; otherwise null |
| `blocked_by_user_id` | uuid | Nullable external Accounts User ID |
| `blocked_at` | timestamptz | Nullable |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |
| `version` | bigint | Required concurrency token |

Checks: `physical_quantity >= reserved_quantity >= 0`; when blocked, `block_reason` and `blocked_at` are required; when unblocked, block metadata is null. A soft block rejects new reservations but does not invalidate existing reservations. Inventory alone may change physical/reserved quantities.

### `inventory.stock_reservations`

One header per Checkout for its entire reservation lifecycle. The unique CheckoutId prevents duplicate reservations after request timeouts/retries.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `checkout_id` | uuid | Required external Checkout ID, unique |
| `order_id` | uuid | Nullable external Orders ID; set once when the pending Order is created |
| `payment_intent_id` | uuid | Nullable external Payments ID; set once before payment can start |
| `status` | varchar(24) | `ACTIVE`, `PAYMENT_PROTECTED`, `CONSUMED`, `RELEASED`, `EXPIRED` |
| `reservation_version` | bigint | Last accepted reservation version; `0` only for a pre-reservation cancellation tombstone |
| `request_hash` | varchar(128) | Required hash of the last accepted reservation request; null only for a cancellation tombstone |
| `confirmation_idempotency_key` | varchar(200) | Nullable; unique when set; stable Protect command key |
| `expires_at` | timestamptz | Canonical Inventory deadline, set once to `clock_timestamp() + interval '5 minutes'` after reservation succeeds; null only for a cancellation tombstone created when cancellation wins before `ReserveStock` |
| `payment_protection_started_at` | timestamptz | Nullable; set when status becomes `PAYMENT_PROTECTED` |
| `release_reason` | varchar(40) | Nullable; `CUSTOMER_ABANDONED`, `OWNER_LOGOUT`, `LOGOUT_ALL`, `RESERVATION_FAILED`, `CHECKOUT_EXPIRED`, `PAYMENT_FAILED`, `PAYMENT_VOIDED`, `PAYMENT_CANCELLED`, `CONFIRMATION_ABORTED` |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |
| `released_at` | timestamptz | Nullable |
| `consumed_at` | timestamptz | Nullable |

Checks: `payment_intent_id` may be set only after `order_id` is set; both IDs are immutable once populated. `expires_at` is null only for a pre-reservation cancellation tombstone: `status = RELEASED`, `reservation_version = 0`, `request_hash IS NULL`, no line rows, both external IDs null, `payment_protection_started_at IS NULL`, and release reason is `CUSTOMER_ABANDONED`, `OWNER_LOGOUT`, `LOGOUT_ALL`, or `RESERVATION_FAILED`. `request_hash IS NULL` and version 0 are allowed only for that tombstone. All real reservations have a positive reservation version, a request hash, and a deadline; they retain the original deadline/hash/version after release/expiry. `payment_protection_started_at` is required for `PAYMENT_PROTECTED` and `CONSUMED`; it remains populated after a protected reservation is released. `consumed_at` is set only for `CONSUMED`; `released_at` is set for `RELEASED`/`EXPIRED`. `release_reason` is required for `RELEASED`/`EXPIRED`; `EXPIRED` requires `CHECKOUT_EXPIRED`; `CONFIRMATION_ABORTED`, `PAYMENT_FAILED`, `PAYMENT_VOIDED`, and `PAYMENT_CANCELLED` require a previously protected reservation. `CONFIRMATION_ABORTED` is valid only for a confirmed pre-provider abort: either `CheckoutConfirmationAborted` with both OrderId and PaymentIntentId null, or `OrderCancelled` with OrderId populated and PaymentIntentId null. Payment-failure/void/cancel release requires the exact bound OrderId and PaymentIntentId. A pre-provider PaymentIntent cancellation is valid only when Payments proves no provider operation started. No administrator may force-release protected stock. `PAYMENT_PROTECTED` never becomes `EXPIRED` due to the five-minute checkout TTL. Payments owns all payment deadlines and outcome states; Inventory does not infer release from elapsed time.

Idempotency: for the same CheckoutId and `reservation_version`, the same request hash returns the prior result; a different hash at the same version or an older version is rejected. A higher reservation version replaces the entire line set atomically only while the reservation is `ACTIVE`. Once protected, edit requests are rejected. A cancellation tombstone stores the permanently unique CheckoutId and terminally rejects every delayed or duplicate `ReserveStock` for that checkout, regardless of reservation version/hash. `ReleaseActiveReservation` therefore needs only CheckoutId and a release reason; it must not depend on a possibly stale line version or request hash. A new checkout must use a new CheckoutId.

### `inventory.stock_reservation_items`

| Column | Type | Rules |
|---|---|---|
| `reservation_id` | uuid | FK → `stock_reservations.id` |
| `variant_id` | uuid | External Catalog Variant ID |
| `quantity` | integer | Required, >= 0; zero means this variant was removed during a pre-confirm edit |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

PK: (`reservation_id`, `variant_id`). Keep the item rows after release/consumption for traceability. Active reserved quantity is represented only by positive-quantity items belonging to `ACTIVE` or `PAYMENT_PROTECTED` reservations. A cancellation tombstone has no item rows or `expires_at`, uses `reservation_version = 0` and null `request_hash`, and exists solely to reject any late `ReserveStock` for the CheckoutId.

### `inventory.inventory_movements`

Append-only physical-stock ledger. Reservation allocation/release is not a physical movement.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `variant_id` | uuid | External Catalog Variant ID |
| `movement_type` | varchar(20) | `RECEIPT`, `SALE`, `ADJUSTMENT`, `DAMAGE`, `WRITE_OFF`, `CORRECTION` |
| `quantity_delta` | integer | Required, non-zero; positive adds stock, negative removes stock |
| `quantity_before` | integer | Required, >= 0 |
| `quantity_after` | integer | Required, >= 0; equals before + delta |
| `source_type` | varchar(40) | e.g. `PAYMENT_CAPTURE`, `ADMIN_ADJUSTMENT`, `GOODS_RECEIPT` |
| `source_id` | uuid | Nullable source aggregate ID |
| `idempotency_key` | varchar(200) | Required, unique |
| `reason` | varchar(500) | Nullable for system movements; required for manual adjustments, damage, write-offs, and corrections |
| `actor_user_id` | uuid | Nullable external Accounts user ID; null for system actions |
| `created_at` | timestamptz | Required |

Inventory behavior and transaction rules:
- `physical_quantity >= reserved_quantity >= 0` at all times. `available_quantity` is generated from the two counters and is not stored as an independently maintained value.

- A multi-variant reservation or edit is one Inventory transaction. Lock/update balance rows in ascending `variant_id` order. Use conditional atomic updates or row locks; reject the entire request if any line lacks stock or is blocked. Never partially reserve. `ReleaseActiveReservation` uses the unique CheckoutId reservation header: if the header exists, lock and release only `ACTIVE`; if it does not exist because `ReserveStock` is still in flight, insert a `RELEASED` tombstone with that CheckoutId, `reservation_version = 0`, null request hash, no item rows, no external Order/PaymentIntent IDs, and no deadline. `ReserveStock` and cancellation serialize on the unique header; whichever wins prevents a late request from leaking reserved stock. Checkout also sends this command when a failed reservation is terminal, so a delayed duplicate cannot reserve stock later. A tombstone rejects all future reserve requests for that CheckoutId. A new user checkout must receive a new CheckoutId.
- Catalog owns `max_per_checkout_quantity` (default five) per variant; Checkout validates it. Inventory enforces stock availability and never owns the catalog quantity policy.
- Inventory calculates the canonical five-minute `expires_at` with its own database clock in the same transaction that first reserves all requested lines. The deadline is returned to Checkout as a read-only mirror. Edits update quantities/version but never change this deadline. A repeated request returns the original deadline. The same transaction stores a `ScheduleExpireReservation` message through Inventory Bus Outbox; the scheduled message uses the stable ReservationId correlation key and canonical deadline.
- Confirm/Protect and expiry contend on the same `stock_reservations` row. After obtaining the row lock, Protect checks `status = ACTIVE` and `expires_at > clock_timestamp()`; if expired it fails. Expiry checks `status = ACTIVE` and `expires_at <= clock_timestamp()`; if still active it atomically releases all line quantities and marks `EXPIRED`. Whichever transaction changes the state first wins. If expiry wins, Confirm fails before any provider call; if Protect wins, expiry is a no-op.
- `PAYMENT_PROTECTED` reservations are never released by the five-minute TTL, payment-window deadline, process crash, logout, account deletion, or elapsed time. Before an Order exists, Checkout may release an unbound protected reservation only through `CheckoutConfirmationAborted`, emitted after a definitive pre-provider abort and only when both external IDs are null and no PaymentIntent/provider operation exists. After an Order is created, its OrderId is bound to Inventory; if no PaymentIntent exists, Orders must cancel the pending Order and publish the matching `OrderCancelled` fact. Once a PaymentIntent exists, Checkout must finish/retry binding it; after binding, Payments must establish authoritative terminal non-capture/void (or prove that an unstarted Intent is cancelled), Orders must publish matching `OrderCancelled`, and Inventory alone releases its reservation in response. Unknown/pending authorization, capture, or void remains protected and is escalated to manual reconciliation.
- After Order creation, Checkout sends idempotent `BindReservationOrder`; Inventory stores the matching `order_id` once. After PaymentIntent creation, Checkout sends idempotent `BindReservationPayment`; Inventory stores the matching `payment_intent_id` once. The PaymentIntent ID cannot be bound without the matching Order ID. No provider attempt may start until both bindings, the Orders-side PaymentIntent binding, and Checkout's `READY_FOR_PAYMENT` state have committed. If PaymentIntent creation succeeds but a binding response is lost, recovery repeats the same idempotent creation/binding operations; it must not cancel or release the reservation while the result is unresolved.
- On `PaymentCaptured`, verify event `checkout_id`, `order_id`, and `payment_intent_id` match the protected reservation. In one Inventory transaction, insert one `SALE` movement per variant using a unique key derived from payment attempt and variant, decrement physical and reserved quantities, and mark the reservation `CONSUMED`. Duplicate or mismatched events cannot decrement stock.
- For a bound PaymentIntent, Payments publishes `PaymentTerminalFailure` only after authoritative terminal non-capture/void. Orders consumes it, atomically marks the matching pending Order `CANCELLED`, and publishes `OrderCancelled` through its Consumer Outbox. `OrderCancelled` includes CheckoutId, OrderId, nullable PaymentIntentId, terminal reason, and source event identity. Inventory consumes it, verifies all bound identifiers (including an exact null match when no PaymentIntent was ever created), releases all reserved counters, and marks the reservation `RELEASED` in one transaction. Promotions and Rewards release their holds from the same fact; Checkout marks itself `CANCELLED`. All consumers are idempotent. Before an Order exists, a definitive pre-provider abort is recorded by Checkout and publishes `CheckoutConfirmationAborted`; Inventory releases only an unbound `PAYMENT_PROTECTED` reservation, and Promotions/Rewards release any holds created earlier in Confirm. If an Order exists but no PaymentIntent exists, Orders must cancel it and publish `OrderCancelled`. If PaymentIntent creation succeeded but binding is unresolved, confirmation recovery completes binding first; it must not cancel/release while the result is unknown. A contradictory late capture after a terminal non-capture/cancel fact is a provider discrepancy: move the PaymentIntent to `MANUAL_REVIEW`, record the conflicting provider evidence and alert operators; do not silently recreate stock, reopen the cancelled Order, or publish a second `PaymentCaptured`. Financial remediation is an operator/legal process and any refund workflow is outside v1. `PaymentTerminalFailure` carries CheckoutId, OrderId, PaymentIntentId, optional final PaymentAttemptId, terminal outcome (`FAILED`, `VOIDED`, or pre-provider `CANCELLED`), provider/account identity, provider reference, and source provider-event ID. `OrderCancelled` carries CheckoutId, OrderId, nullable PaymentIntentId, terminal reason, and the PaymentTerminalFailure/source event identity. Inventory requires exact matches, including null PaymentIntentId when no Intent was created. It records `PAYMENT_FAILED`, `PAYMENT_VOIDED`, or `PAYMENT_CANCELLED` as the release reason according to the terminal outcome; an `OrderCancelled` event for a protected reservation that has an OrderId but no PaymentIntentId uses `CONFIRMATION_ABORTED`. This is a confirmed pre-provider abort, not a payment failure.
- Admin adjustment: set `new_reservations_blocked = true`, stop new reservations, wait until `reserved_quantity = 0`, then lock/recheck the balance, update physical quantity, insert the movement, and optionally unblock. If reservations remain, reject the adjustment. Do not lower physical stock below reserved quantity. The current block stores actor, reason, and timestamp in `inventory_balances`; every block/unblock action is also written to the structured administrator audit log. `inventory_movements` records physical quantity changes only and must not contain zero-quantity block events. The adjustment movement stores actor/reason and before/after quantities. A protected reservation cannot be forcibly released by an administrative stock adjustment.
- Publish `StockAvailabilityIncreased` through Inventory Bus Outbox whenever a variant becomes reservable because `available_quantity` changes from zero to positive or a reservation block is removed while availability is positive. Notifications rechecks that the Catalog variant remains purchasable and queries Inventory's current availability/block state before queuing stock alerts. A sale that decreases physical and reserved quantities equally does not create a new availability event.

When an `ACTIVE` reservation expires, Inventory releases all line quantities, marks the header `EXPIRED`, and publishes `ReservationExpired` through its Bus Outbox in the same transaction. Checkout consumes the event and changes only a still-pre-confirm active Checkout to `EXPIRED`; late/duplicate events are no-ops for already terminal or confirmed Checkout states. Inventory schedules `ExpireReservation` with a stable ReservationId correlation key after the reservation transaction commits. The message is a wake-up signal only; the handler rechecks the reservation state and canonical deadline.

Indexes: unique `stock_reservations.checkout_id`; reservation expiry (`status`, `expires_at`) filtered to `ACTIVE`; protected reservations by `payment_intent_id` where non-null; reservation items by `variant_id`; movement history (`variant_id`, `created_at DESC`); unique movement `idempotency_key`.

## Cross-Module Contracts and Failure Handling

- Catalog supplies the valid VariantId and variant lifecycle facts. Inventory owns all stock quantities and reservations.
- Checkout uses `IRequestClient` contracts for reservation, full-set edits, protection, and Order/PaymentIntent binding.
- Inventory publishes `ReservationExpired` after a pre-Confirm expiry/release and `StockAvailabilityIncreased` when a variant becomes reservable.
- Inventory consumes `PaymentCaptured` and matching `OrderCancelled`; it does not query Orders or Payments tables.
- Reservation protection can be removed only through the terminal lifecycle defined in this phase and the Orders/Payments contracts.

