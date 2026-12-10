# Phase 04 — Cart and Checkout

## Objective

Implement the shared customer cart, pre-Confirm checkout snapshot/editing, price acknowledgement, reservation coordination, cross-device editing, and confirmation recovery. Phase 05 adds coupon/reward holds to Confirm; Phase 06 completes Order and PaymentIntent integration.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`.

## Prerequisites

Phase 00 Platform Foundation, Phase 01 Accounts, Phase 02 Catalog, and Phase 03 Inventory.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Cart | `cart` / `CartDbContext` |
| Checkout | `checkout` / `CheckoutDbContext` |

## Approved Business Rules

## 1.8 Cart rules

- One server-side cart per customer, shared across authenticated devices.
- Cart changes from one device are visible to other devices.
- Adding an existing variant increases that cart line's quantity.
- Cart expiration: 30 days of inactivity or immediately on logout.
- Meaningful cart modifications may reset the inactivity timer; passive viewing does not.
- Cart does not reserve stock.
- The active checkout snapshot is separate from the cart. Clearing the cart does not automatically cancel a checkout owned by another device.

## 1.12 Checkout and order rules

- Guest checkout is forbidden; authentication is required.
- Customer must have a valid address for every order.
- At most one checkout per customer may be in reservation/confirmation/payment-pending states. Multiple devices resume the same checkout rather than reserve a second set of stock. A new checkout is permitted after the confirmed checkout reaches a terminal completed/cancelled state.
- Before Confirm, customer may add/remove variants and change quantities, subject to price acknowledgement and stock availability.
- Concurrent edits across devices must detect stale checkout versions; a stale client must reload/reconcile rather than overwrite newer changes.
- Confirm locks purchase contents for both devices. Duplicate confirmation/payment start must be safe/idempotent.
- After Confirm, customer cannot edit or cancel the pending-payment purchase.
- Checkout states include `RESERVATION_PENDING`, `ACTIVE`, `CONFIRMING`, `CONFIRMED`, `COMPLETED`, `RESERVATION_FAILED`, `EXPIRED`, `ABANDONED`, and `CANCELLED`. A `CONFIRMED` Checkout remains the customer's active Checkout while payment is pending/unknown; the one-active-Checkout uniqueness rule includes this state. Order states are `PENDING_PAYMENT`, `COMPLETED`, and `CANCELLED`. A checkout that expires before Confirm has no Order; a confirmed pending-payment Order is cancelled only after the payment outcome is definitively non-captured.
- Orders preserve purchase-time product/variant description, SKU, unit price, discounts/totals, currency, and address snapshots. Later Catalog edits do not rewrite completed orders.
- Completed orders remain visible in order history even if the product is later deactivated.
- Every completed order has an invoice, retained with the order and sent by email.
- Current purchase lifecycle ends at `COMPLETED`; future fulfillment/delivery state is separate.

## Checkout-to-Payments Boundary

Checkout never calls the payment provider. During Confirm, after Inventory protection and any discount hold succeed, it creates one pending Order and one `AWAITING_ACTIVATION` PaymentIntent through their owning modules, binds matching IDs to Inventory and Orders, then commits Checkout as `CONFIRMED` and publishes `ActivatePaymentIntent` through Checkout Bus Outbox. Payments activates the Intent and publishes `PaymentIntentActivated`; Checkout sets `READY_FOR_PAYMENT` only after validating matching IDs. A customer Pay action is accepted only after readiness. Payment provider lifecycle, states, attempts, authorization/capture, windows, and reconciliation are specified in Phase 06.

## Use Cases and Workflows

## 3.5 Cart and multi-device behavior

Cart operations apply to the customer's single server-side cart. Adding an existing variant merges quantity; update/remove/clear operations persist server-side. Cart changes are visible on all devices. Cart expires after 30 days of inactivity and clears on logout. Cart never reserves stock.

At most one checkout per customer may be in reservation, active, confirming, or confirmed/payment-pending states. A second device resumes the same checkout and must not create another reservation. Concurrent edits use checkout version/concurrency detection; stale versions are rejected/reloaded. Confirm from either device locks purchase contents and prevents duplicate payment starts. A new checkout is allowed after the confirmed checkout reaches completed/cancelled state.

## Start Checkout and Reserve Stock

1. Require an authenticated customer, a non-empty cart, and an order address owned by that customer.
2. Read current Catalog product/variant status and USD prices. Reject inactive/unpurchasable items; do not silently remove them. Show stale-price changes and require acknowledgement.
3. Validate the Catalog-owned per-variant quantity limit (maximum five units).
4. Persist a `RESERVATION_PENDING` Checkout with stable CheckoutId, version, request hash, and immutable item/price snapshot.
5. Request Inventory's all-or-nothing reservation using that identity. On success, store its returned five-minute deadline as a mirror and mark Checkout `ACTIVE`; on definitive stock failure, mark `RESERVATION_FAILED` without partial reservation.
6. If request/response is interrupted, retry the same CheckoutId/version/hash; Inventory returns the original reservation/deadline or definitive result.

## 3.7 Edit, abandon, expire, and confirm checkout

**Pre-confirm edit:** Checkout first persists the target item snapshot, increments `reservation_version` when the VariantId/quantity set changes, stores the canonical request hash, marks reservation synchronization `PENDING`, and schedules recovery in its Bus Outbox. It then requests an atomic full-set replacement from Inventory. Inventory either replaces all reserved quantities or changes nothing; the old reservation remains intact on a definitive stock failure. Checkout marks the edit `REJECTED` and blocks Confirm on a definitive rejection; the customer can revise the target set using a higher version or abandon. A timeout leaves the operation `PENDING` and recovery repeats the same version/hash. Checkout marks synchronization `SYNCHRONIZED` only after Inventory confirms the same version/hash. Confirm is allowed only when synced version equals current reservation version. Reducing/removing a line releases quantities only after Inventory's atomic replacement succeeds. Recalculate prices/totals from current server prices. Keep the original checkout deadline; edits never reset TTL. Price/address/discount-only changes do not call Inventory. Price changes require acknowledgement.

**Abandon before Confirm:** mark Checkout `ABANDONED` and send `ReleaseActiveReservation` through Checkout Bus Outbox with CheckoutId and terminal release reason. Inventory releases an existing ACTIVE reservation or creates a cancellation tombstone if ReserveStock has not arrived; a late ReserveStock is rejected. Cart remains unless logout occurs.

**Expiry:** expiry handler and Confirm contend on the Inventory reservation row in one Inventory transaction. If expiry first changes `ACTIVE` to `EXPIRED`, it releases reserved counters and publishes `ReservationExpired`; Checkout mirrors `EXPIRED`. If an abandon/logout cancellation races a delayed ReserveStock, Inventory's idempotent cancellation tombstone prevents a late reservation from being created. Confirm fails before any payment-provider call. If Confirm first changes `ACTIVE` to `PAYMENT_PROTECTED`, the expiry handler does nothing. A five-minute expiry applies only before Confirm.

**Confirm:** persist Checkout as `CONFIRMING`, immutable customer/address/item snapshots, and a stable confirmation idempotency key. Perform full Catalog/quantity/price acknowledgement/address/discount validation once. Ask Inventory to protect the reservation; Protect and expiry lock the same Inventory row and compare the canonical deadline with `clock_timestamp()`. If expiry won, stop before any provider request. Reserve the selected coupon OR reward point in its owning module. Create one pending Order; bind OrderId to Inventory and the selected Promotions/Rewards redemption; create one PaymentIntent in `AWAITING_ACTIVATION`; bind PaymentIntentId to Inventory and Orders; then commit Checkout with `status = CONFIRMED` and `confirmation_stage = PAYMENT_ACTIVATION_PENDING`, and publish `ActivatePaymentIntent` through Checkout Bus Outbox. Payments changes the bound Intent to `READY`, starts the 10-minute payment window, and publishes `PaymentIntentActivated`; Checkout records `READY_FOR_PAYMENT` only after validating the matching event. A `ResumeCheckoutConfirmation` command is stored through Checkout Bus Outbox with the `CONFIRMING` state; recovery also re-emits activation while a confirmed Checkout remains `PAYMENT_ACTIVATION_PENDING`. Every step resumes from `confirmation_stage` using the same module-owned idempotency key. Owner logout during `CONFIRMING` does not cancel an accepted Confirm operation; recovery completes it or records a definitive abort. While `RESERVATION_PENDING`, `ResumeCheckoutReservation` retries with the same CheckoutId/reservation-version/hash. A pre-confirm cancellation racing with ReserveStock is made safe by Inventory's cancellation tombstone. No provider operation starts until Checkout is `CONFIRMED` and all bindings succeed. If Confirm definitively aborts before an Order exists, Checkout publishes `CheckoutConfirmationAborted`; Inventory, Promotions, and Rewards release only matching unbound reservation/holds. If an Order exists before PaymentIntent creation, Orders cancels it and publishes matching `OrderCancelled`; Inventory releases only when CheckoutId/OrderId match and PaymentIntentId is null. If PaymentIntent creation succeeds but binding is unresolved, recovery completes binding before cancellation. If the bound Intent must be cancelled before Pay starts, Payments marks it `CANCELLED` and publishes `PaymentTerminalFailure`; Orders then publishes `OrderCancelled`. After PaymentIntent binding, Payments publishes `PaymentTerminalFailure` only after definitive non-capture/void or a verified unstarted-Intent cancellation; Orders publishes `OrderCancelled`, and Inventory releases only after matching all bound IDs. Start payment separately with a customer-action idempotency key; a later deliberate attempt creates a new PaymentAttempt, not a second PaymentIntent. Normal customer edit/cancel is prohibited after Confirm.

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-CART-001` | One Active Cart |
| `FR-CART-002` | Server-Side Cart |
| `FR-CART-003` | Shared Cart Across Devices |
| `FR-CART-004` | Add Variant |
| `FR-CART-005` | Merge Same Variant |
| `FR-CART-006` | Update Quantity |
| `FR-CART-007` | Remove Item |
| `FR-CART-008` | View Cart |
| `FR-CART-009` | Clear Cart |
| `FR-CART-010` | Cart Item Expiration |
| `FR-CART-011` | No Reservation in Cart |
| `FR-CHECK-001` | Account Required |
| `FR-CHECK-002` | No Guest Checkout |
| `FR-CHECK-003` | Proceed to Checkout |
| `FR-CHECK-004` | Validate Product State |
| `FR-CHECK-005` | Validate Current Price |
| `FR-CHECK-006` | Handle Stale Price |
| `FR-CHECK-007` | Require Price Acknowledgement |
| `FR-CHECK-008` | Validate Available Stock |
| `FR-CHECK-009` | Atomic Reservation |
| `FR-CHECK-010` | Handle Unavailable Product |
| `FR-CHECK-011` | Customer Resolution |
| `FR-CHECK-012` | Validate Product State Before Authorization |
| `FR-CHECK-013` | Validate Reservation Before Authorization |
| `FR-CHECK-014` | Fixed Checkout TTL |
| `FR-CHECK-015` | Release Reservation on Logout |
| `FR-CHECK-016` | Reservation Independent of Passive Session Expiration |
| `FR-CHECK-017` | Expired Checkout Rejected |
| `FR-CHECK-018` | Duplicate Confirmation Protection |
| `FR-CHECK-019` | Address Required for Every Order |
| `FR-CHECK-020` | Lock Purchase After Confirm |
| `FR-PENDING-001` | Create Pending Payment Order |
| `FR-PENDING-002` | Edit Before Confirm Only |
| `FR-PENDING-003` | Preserve Reservation Deadline While Editing |
| `FR-PENDING-004` | Adjust Reservation During Pre-Confirm Edit |
| `FR-PENDING-005` | Lock Purchase After Confirm |
| `FR-PENDING-006` | Completed Order Immutable |
| `FR-PENDING-007` | Hard-Deactivation Payment Inconsistency |
| `FR-MULTI-001` | Shared Customer Cart |
| `FR-MULTI-002` | One Active Checkout |
| `FR-MULTI-003` | Resume Active Checkout |
| `FR-MULTI-004` | Cross-Device Checkout Editing |
| `FR-MULTI-005` | Confirm Locks Purchase |
| `FR-MULTI-006` | Non-Owner Device Logout |
| `FR-MULTI-007` | Checkout-Owner Device Logout |
| `FR-MULTI-008` | Logout-All |

## Database Design

## 5.7 Cart schema

### `cart.carts`

One shared server-side Cart per Customer.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `customer_id` | uuid | Required external Accounts User ID, unique |
| `last_activity_at` | timestamptz | Required |
| `expires_at` | timestamptz | Required; last meaningful mutation + 30 days |
| `version` | bigint | Required concurrency token |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

### `cart.cart_items`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `cart_id` | uuid | FK → `carts.id` |
| `variant_id` | uuid | External Catalog Variant ID |
| `quantity` | integer | Required, positive |
| `last_known_unit_price` | numeric(18,2) | Required, non-negative; display/staleness hint only, not authoritative |
| `price_observed_at` | timestamptz | Required |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

Unique (`cart_id`, `variant_id`). Cart changes are visible across devices. Existing variant line quantity is updated rather than duplicated. Cart never reserves inventory. On logout, clear cart items but retain the cart row. Expiration is based on meaningful mutations, not passive viewing. When a customer returns after expiry, clear expired items and reuse the same unique Cart row with a new 30-day deadline; do not create a second Cart. During checkout, Cart remains separate; Checkout uses its own immutable snapshot.

## 5.8 Checkout schema

Checkout owns the pre-order purchase snapshot and orchestrates reservation/confirmation. `customer_id`, `owner_session_id`, `address_id`, `product_id`, `variant_id`, `coupon_id`, `reward_redemption_id`, and `order_id` are external IDs.

### `checkout.checkouts`

Checkout is the durable pre-order purchase aggregate and the coordinator for Confirm. It stores progress and external IDs so a retry can resume a partially completed cross-module workflow without creating duplicate reservations, redemptions, orders, or payment intents.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `customer_id` | uuid | Required external Accounts User ID |
| `owner_session_id` | uuid | Required external Accounts UserSession ID; identifies the device whose explicit logout cancels pre-confirm Checkout |
| `address_id` | uuid | Nullable external Accounts Address ID until Confirm |
| `customer_snapshot` | jsonb | Nullable until Confirm; immutable customer name/email snapshot |
| `address_snapshot` | jsonb | Nullable until Confirm; immutable recipient/address/contact snapshot |
| `snapshot_schema_version` | smallint | Nullable until snapshots are set; identifies JSON contract version |
| `order_id` | uuid | Nullable external Orders ID; unique when set |
| `payment_intent_id` | uuid | Nullable external Payments ID; unique when set |
| `coupon_id` | uuid | Nullable external Promotions Coupon ID |
| `coupon_redemption_id` | uuid | Nullable external Promotions reservation/redemption ID |
| `reward_redemption_id` | uuid | Nullable external Rewards reservation/redemption ID |
| `discount_type` | varchar(12) | `NONE`, `COUPON`, `REWARD` |
| `discount_code_snapshot` | varchar(80) | Nullable coupon code snapshot |
| `status` | varchar(24) | `RESERVATION_PENDING`, `ACTIVE`, `CONFIRMING`, `CONFIRMED`, `RESERVATION_FAILED`, `EXPIRED`, `ABANDONED`, `CANCELLED`, `COMPLETED` |
| `confirmation_stage` | varchar(32) | `NOT_STARTED`, `STOCK_PROTECTED`, `DISCOUNTS_RESERVED`, `ORDER_CREATED`, `ORDER_BOUND`, `PAYMENT_INTENT_CREATED`, `PAYMENT_INTENT_BOUND`, `PAYMENT_ACTIVATION_PENDING`, `READY_FOR_PAYMENT` |
| `expires_at` | timestamptz | Nullable while `RESERVATION_PENDING`; copied from Inventory's canonical five-minute deadline after reservation succeeds; never slides |
| `version` | bigint | Required optimistic concurrency token; increments on every accepted Checkout mutation |
| `reservation_version` | bigint | Required, starts at 1; increments only when the reserved VariantId/quantity set changes |
| `reservation_request_hash` | varchar(128) | Required SHA-256 of the canonical sorted VariantId/quantity set for the current target snapshot |
| `reservation_synced_version` | bigint | Nullable; last reservation version accepted by Inventory |
| `reservation_sync_status` | varchar(16) | `PENDING`, `SYNCHRONIZED`, `REJECTED`; starts `PENDING` |
| `reservation_sync_failure_code` | varchar(120) | Nullable sanitized definitive failure; required only for `REJECTED` |
| `reservation_synchronized_at` | timestamptz | Nullable; last successful synchronization time |
| `pricing_version` | integer | Required; increments when quantity, price, or discount changes |
| `acknowledged_pricing_version` | integer | Nullable; Confirm requires equality with `pricing_version` |
| `source_cart_version` | bigint | Nullable source Cart version snapshot |
| `subtotal` | numeric(18,2) | Required, >= 0 USD |
| `discount_total` | numeric(18,2) | Required, >= 0 and <= subtotal - 0.01 USD |
| `grand_total` | numeric(18,2) | Required, > 0 USD; equals subtotal - discount_total |
| `currency_code` | char(3) | Required, `USD` |
| `confirmation_idempotency_key` | varchar(200) | Nullable until Confirm; unique when present |
| `confirmation_started_at` | timestamptz | Nullable |
| `confirmed_at` | timestamptz | Nullable |
| `last_failure_code` | varchar(120) | Nullable sanitized module/error code for the latest failed Confirm step |
| `last_failure_at` | timestamptz | Nullable |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

Checks: a null `expires_at` means Inventory never committed a successful reservation; it may occur while `RESERVATION_PENDING` or `RESERVATION_FAILED`, and may remain null when such a Checkout is abandoned/cancelled before reservation creation. Once Inventory returns a successful reservation, Checkout stores that deadline unchanged for the Checkout's entire lifetime, including terminal states. `reservation_sync_status = SYNCHRONIZED` requires `reservation_synced_version = reservation_version` and null `reservation_sync_failure_code`; `PENDING`/`REJECTED` cannot Confirm; `REJECTED` requires a failure code; `customer_snapshot`, `address_snapshot`, and `snapshot_schema_version` become required before the Checkout enters `CONFIRMED`; discount identifiers match `discount_type`; coupon and reward redemption cannot both be set; grand total is strictly positive for v1 (free/zero-payable orders are not supported). In the Checkout transaction, validate `sum(checkout_items.line_subtotal) = checkouts.subtotal`, `sum(checkout_items.allocated_discount) = checkouts.discount_total`, and `sum(checkout_items.line_total) = checkouts.grand_total`. The selected address belongs to the customer and the snapshots are captured at Confirm, before Orders creates the Order; changing/deleting an Account address later cannot change this purchase. `last_failure_code`/`last_failure_at` record the latest sanitized Confirm/coordination failure for diagnosis; never store stack traces, provider secrets, or payment credentials in Checkout. `order_id` and `payment_intent_id` are each unique when present.

At most one active Checkout per customer using a partial unique index on `customer_id` where status is `RESERVATION_PENDING`, `ACTIVE`, `CONFIRMING`, or `CONFIRMED`. A Checkout with `reservation_sync_status = PENDING` stores `ScheduleResumeCheckoutReservation` through Checkout Bus Outbox in the same transaction as the target item/version/hash change; the MassTransit scheduled message uses a stable CheckoutId identity and retries/queries `ReserveStock` with the same CheckoutId/reservation-version/hash if the request/response is interrupted. Confirm requires `reservation_sync_status = SYNCHRONIZED` and `reservation_synced_version = reservation_version`. A pre-confirm cancellation sends `ReleaseActiveReservation` with only the CheckoutId and terminal release reason; Inventory's unique header or tombstone makes the race safe. `reservation_version` changes only when a line is added, removed, or its quantity changes; price, address, acknowledgement, or discount-only changes do not change it. A line-set edit commits the new Checkout item snapshot, increments `reservation_version`, updates `reservation_request_hash`, sets `reservation_sync_status = PENDING`, and schedules recovery before calling Inventory. The previous Inventory reservation remains unchanged until the full replacement succeeds. A definitive Inventory rejection sets `REJECTED`, keeps the prior reservation intact, and blocks Confirm; the customer may revise the target line set and submit a higher version or abandon the Checkout. A timeout is unknown and leaves sync `PENDING`; recovery repeats the exact version/hash. On success, Checkout sets `reservation_synced_version` to the accepted version and `SYNCHRONIZED`. Price/address/discount-only changes do not call Inventory. `version` increments for every accepted Checkout mutation, while `pricing_version` increments for quantity, price, or discount changes. A stale recovery schedule is a no-op after the Checkout is no longer pending. Including `CONFIRMED` prevents a second checkout while payment is pending or unknown. `COMPLETED`, `CANCELLED`, `EXPIRED`, `ABANDONED`, and `RESERVATION_FAILED` are terminal for that Checkout. Orders publishes its terminal outcome; Checkout updates to `COMPLETED` or `CANCELLED` from the corresponding fact.

Confirm workflow: Checkout validates Catalog status/prices, quantity limits, pricing acknowledgement, address ownership, and selected discount before payment authorization. It requires the latest line-set reservation to be synchronized with Inventory before Confirm. It commits `CONFIRMING`, immutable customer/address/item snapshots, and a stable confirmation idempotency key. It then (1) asks Inventory to protect the still-unexpired reservation, (2) reserves the selected coupon OR reward point, (3) creates one `PENDING_PAYMENT` Order, (4) binds the OrderId to Inventory and the selected Promotions/Rewards redemption and records `ORDER_BOUND`, (5) creates one PaymentIntent in `AWAITING_ACTIVATION`, (6) binds the PaymentIntentId to Inventory and Orders, and (7) commits Checkout with `status = CONFIRMED` and `confirmation_stage = PAYMENT_ACTIVATION_PENDING`, and publishes `ActivatePaymentIntent` through Checkout Bus Outbox. Payments changes the Intent to `READY`, starts the 10-minute payment window, and publishes `PaymentIntentActivated` through Payments Bus Outbox. Checkout consumes that fact and advances `confirmation_stage` to `READY_FOR_PAYMENT`. No Pay attempt/provider operation may start before Payments is `READY` and Checkout has recorded `READY_FOR_PAYMENT`. Each module stores an idempotency key/unique CheckoutId or OrderId and returns the same result after a timeout. Checkout's `confirmation_stage` records the last completed step. A `ResumeCheckoutConfirmation` message is committed through the Checkout Bus Outbox with the `CONFIRMING` state so a process restart can resume the same workflow. The recovery handler also re-emits `ActivatePaymentIntent` if Checkout is `CONFIRMED` but `confirmation_stage` is `PAYMENT_ACTIVATION_PENDING`; Payments idempotently returns/emits the existing activation fact without resetting the payment window. Checkout advances to `READY_FOR_PAYMENT` only after consuming a matching `PaymentIntentActivated` event. If confirmation definitively aborts before an Order exists, Checkout first uses the stable CheckoutId to verify through Orders that no Order was created and confirms no PaymentIntent/provider operation exists; a timeout or unknown result is not a definitive abort. Checkout then records a terminal abort and publishes `CheckoutConfirmationAborted` with CheckoutId, confirmation idempotency key, and terminal reason; Inventory, Promotions, and Rewards release only matching unbound reservation/holds. If an Order exists before a PaymentIntent is created, Orders owns cancellation and publishes `OrderCancelled`; Inventory releases only after matching CheckoutId/OrderId and a null PaymentIntentId. If a PaymentIntent has been created, recovery must complete the stable binding steps; if cancellation is required, Payments must first establish that no provider operation was started, cancel the unstarted Intent, and publish `PaymentTerminalFailure` so Orders can publish `OrderCancelled`. Once the PaymentIntent is bound, Payments must establish definitive non-capture/void, Orders must publish matching `OrderCancelled`, and Inventory releases only after validating the event's CheckoutId/OrderId/PaymentIntentId. A confirmed Checkout is not customer-editable or customer-cancellable. `UNKNOWN` payment remains `CONFIRMED` and keeps the one-active-Checkout constraint. Payment attempts start separately through Payments with a customer-action idempotency key; a later deliberate retry creates a new PaymentAttempt, not a second PaymentIntent.

Explicit logout cancels only a pre-confirm Checkout in `RESERVATION_PENDING` or `ACTIVE` when the logging-out session equals `owner_session_id`; logout from another device revokes only that device and clears the shared Cart, without cancelling the Checkout. Logout-all cancels only a pre-confirm Checkout. In those cancellable states, Checkout commits `ABANDONED`/`CANCELLED` and sends `ReleaseActiveReservation` through Bus Outbox with CheckoutId and reason; Inventory releases an existing ACTIVE reservation or writes a cancellation tombstone if ReserveStock has not arrived. `CONFIRMING` means Confirm was accepted: logout does not cancel it, and recovery completes it or records a definitive abort. `CONFIRMED` is never cancelled by logout. Passive short-session expiry does not cancel Checkout. After Confirm, logout/account deletion never directly releases payment-protected inventory.

### `checkout.checkout_items`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `checkout_id` | uuid | Required FK → `checkouts.id`, cascade with disposable Checkout only |
| `product_id` | uuid | Required external Catalog Product ID |
| `variant_id` | uuid | Required external Catalog Variant ID |
| `product_name_snapshot` | varchar(200) | Required |
| `brand_name_snapshot` | varchar(120) | Nullable; resolved brand name at snapshot time |
| `model_name_snapshot` | varchar(120) | Nullable; Catalog model name at snapshot time |
| `model_number_snapshot` | varchar(120) | Nullable; Catalog model number at snapshot time |
| `variant_name_snapshot` | varchar(160) | Required |
| `sku_snapshot` | varchar(80) | Required |
| `option_values_snapshot` | jsonb | Required JSON object |
| `category_ids_snapshot` | jsonb | Nullable before Confirm; required JSON array of Catalog category UUIDs (assigned categories plus ancestors) in the immutable Confirm snapshot |
| `quantity` | integer | Required, positive; <= Catalog variant's configured `max_per_checkout_quantity` |
| `unit_price` | numeric(18,2) | Required, > 0 USD |
| `line_subtotal` | numeric(18,2) | Required; equals quantity × unit_price |
| `allocated_discount` | numeric(18,2) | Required, default 0, between 0 and line_subtotal |
| `line_total` | numeric(18,2) | Required; equals line_subtotal - allocated_discount |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

Unique (`checkout_id`, `variant_id`). Checkout item/total snapshots are recalculated using current Catalog prices at checkout creation and every pre-confirm edit. A stale price requires customer acknowledgement; any price/quantity/discount change increments `pricing_version` and clears the acknowledgement. Concurrent device edits use `version`; stale writes are rejected and reloaded. At Confirm, Checkout obtains the current product/category ancestry from Catalog through its public contract and stores the distinct assigned-category and ancestor IDs in `category_ids_snapshot`; item rows become immutable. Promotions receives these IDs in the `ReserveCoupon` contract and matches its category restrictions without querying Catalog tables. This snapshot represents Catalog eligibility at the Confirm read point and is reused unchanged for idempotent retries. Allocate the final rounded discount across eligible lines using the largest-remainder method: calculate proportional shares without intermediate cent rounding, floor each share to whole cents, then distribute remaining cents by descending fractional remainder with `variant_id` ascending as the tie-breaker. For a reward redemption all merchandise lines are eligible in v1. Validate header/item aggregate totals in the same Checkout transaction.

Checkout reservation contracts:
- Checkout creates `RESERVATION_PENDING` and sends Inventory `ReserveStock` with `checkout_id`, `reservation_version`, a canonical request hash, and desired variant quantities. It does not send an expiry timestamp.
- Inventory creates/updates the reservation and calculates the fixed deadline using its own database clock. The response returns the canonical `expires_at`; Checkout stores it as a mirror. A lost response is recovered by retrying the same CheckoutId/reservation-version/hash, which returns the same deadline.
- Inventory stores the last accepted `reservation_version` and `request_hash`. The hash is SHA-256 over a canonical serialization of the sorted VariantId/quantity pairs only. An exact repeat of the last accepted CheckoutId/version/hash returns the existing reservation/deadline; a different hash at the same accepted version or an older version is rejected. A higher version replaces the full reservation line set atomically only while status is `ACTIVE` and the canonical `expires_at` is still in the future. If the deadline has passed, `ReserveStock` must atomically expire/release the old reservation and return expired even if the scheduled expiry message has not run. A failed higher-version stock check leaves the last accepted reservation/version/hash unchanged, so retrying the failed target may be re-evaluated; it never partially updates stock. Edits never reset the original five-minute expiry. Price-only/address/discount changes do not increment reservation_version or invoke Inventory.
- Confirm atomically asks Inventory to transition `ACTIVE` to `PAYMENT_PROTECTED`; expiry and protection lock the same header and compare `expires_at` to `clock_timestamp()`. If expiry won, payment is not started.
- After Order and PaymentIntent creation, Checkout requests `BindReservationPayment` with the OrderId and PaymentIntentId. Inventory stores both once and validates them against later capture/release messages. No provider attempt starts until binding and Checkout's `CONFIRMED` state are committed.
- If a module call succeeds but Checkout fails to persist its result, retry the same idempotent operation or query by CheckoutId. Receiving schemas enforce unique CheckoutId/OrderId keys for reservation, coupon/reward holds, Order, and PaymentIntent. `RESERVATION_PENDING`/`CONFIRMING` are not completed states. Never create a second reservation/order/PaymentIntent for a repeated request. If cancellation races a delayed `ReserveStock`, Inventory's tombstone keyed by CheckoutId/reservation-version/hash makes cancellation terminal and prevents stock being allocated afterwards.

## Cross-Module Contracts and Failure Handling

- Cart calls Catalog for current variant validity/pricing and Inventory for displayed availability. Cart never reserves stock.
- Checkout uses Inventory request/response for stock reservation, full-set reservation updates, protection, and payment binding.
- Phase 05 adds Promotions/Rewards request/response to reserve one eligible coupon or reward point at Confirm. The request is keyed by CheckoutId. Until Phase 05 is implemented, checkout runs without a discount; payment remains unavailable until any selected discount hold is committed.
- Phase 06 creates one pending Order and one `AWAITING_ACTIVATION` PaymentIntent during Confirm, then binds their IDs before activation; Orders and Payments own those records.
- Confirm, expiry, reservation updates, owner logout, non-owner logout, logout-all, account deletion, and cross-device updates follow the rules in this phase and the global invariants in `AGENTS.md`.

