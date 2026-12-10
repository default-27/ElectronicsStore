# Phase 06 — Orders, Invoices, and Payments

## Objective

Implement immutable purchase records, pending/completed/cancelled order lifecycle, invoices, payment intents, customer payment attempts, provider callbacks, authorization/capture, expiry, and reconciliation.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`, `$external-provider-integration`.

## Prerequisites

Phase 00 Platform Foundation and Phases 01–05. Payment provider credentials/protocol are configuration items and must be selected before external payment integration is enabled.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Orders | `orders` / `OrdersDbContext` |
| Payments | `payments` / `PaymentsDbContext` |

## Approved Business Rules

## Checkout Input Contract

Checkout owns its state machine, multi-device editing, reservation lifecycle, and Confirm orchestration (Phase 04). Orders and Payments consume only the committed immutable purchase snapshot and matching Checkout/Order/PaymentIntent identifiers. Do not introduce a second Checkout model or bypass its readiness/binding checks.

## Payment Invariants

- Online payment only; no COD. Support one provider/method initially behind a provider abstraction. Client redirects are not authoritative; validated provider server confirmations/webhooks are.
- PaymentIntent, PaymentAttempt, and Order have separate lifecycles. Use authorization then capture where supported; validate provider/account identity, references, Order/Attempt IDs, amount, and currency. Do not capture after an ambiguous authorization result.
- Run provider calls outside database transactions/locks. Inventory must already be payment-protected and bound before authorization; persist authoritative capture and `PaymentCaptured` atomically through the Payments Bus Outbox.
- Orders and Inventory consume `PaymentCaptured` independently. Orders completes the Order, creates its Invoice, and publishes `OrderCompleted`; Inventory consumes stock in its own transaction. Detailed activation, attempt, payment-window, failure, and reconciliation rules are specified in the workflows and PaymentIntent/Attempt constraints below.

## 1.14 Orders, invoices, addresses

- Addresses are backend-owned and the server validates customer ownership.
- Every order requires an address.
- Completed orders preserve the purchased address snapshot even if the customer later edits/deletes the address.
- Every completed order has one invoice and invoice email. Invoice/order numbers use Orders-owned sequences; gaps are allowed, uniqueness is mandatory. Invoice retention follows applicable legal/accounting policy.

## Use Cases and Workflows

## 3.9 Payment authorization and capture

1. Before discount reservation, Checkout obtains the current Catalog purchase snapshot, including each line's ProductId and assigned category IDs plus ancestor IDs. Checkout stores those category IDs in the immutable `checkout_items.category_ids_snapshot` at Confirm and passes them with the line/subtotal data to Promotions. Promotions evaluates category restrictions from this contract data and its own restriction tables; it never queries Catalog tables. Checkout first obtains Inventory `PAYMENT_PROTECTED` confirmation; no provider operation starts before this commit.
2. Confirm persists one pending Order and one PaymentIntent, then binds OrderId/PaymentIntentId to Inventory and Orders. The separate customer Pay action is accepted only after the Intent is `READY` and Checkout has recorded `READY_FOR_PAYMENT`; it creates the PaymentAttempt with its customer-request idempotency key and sends `StartPaymentAttempt` through Payments Bus Outbox in the same transaction. The handler persists `AUTHORIZATION_PENDING` and the reconciliation due time, commits, then calls the provider outside the transaction; `CREATED` attempts are recovered by a scheduled `StartPaymentAttempt` if dispatch is interrupted.
3. Perform full business validation once before authorization.
4. Request provider authorization outside DB transaction/locks.
5. Verify authoritative provider result, PaymentAttempt/Order identity, amount, currency, and provider reference.
6. A definitive decline is recorded as `FAILED`; an ambiguous result is `UNKNOWN` and must be reconciled. Do not capture after an ambiguous authorization.
7. After authoritative authorization is verified (and Inventory protection is already established), request capture outside DB transaction. No asynchronous `PaymentAuthorized` publish is treated as a completion barrier.
8. Verify authoritative capture. An unknown capture blocks new attempts and reservation release.
9. In one short Payments transaction, persist captured state and enqueue `PaymentCaptured` through Bus Outbox.
10. Commit; MassTransit dispatches the event to independent consumers.

Do not repeat full product/order validation after authorization. Do not keep DB transactions open across provider calls.

## 3.10 PaymentCaptured consumers

- **Orders:** validate CheckoutId, OrderId, PaymentIntentId, PaymentAttemptId, amount, currency, and provider identity; mark the Order `COMPLETED`, create the unique Invoice row, append status history, and publish `OrderCompleted` with `qualifying_merchandise_total` in the same transaction.
- **Inventory:** validate CheckoutId/OrderId/PaymentIntentId against the protected reservation; in one Inventory transaction, decrement physical and reserved quantities, append one idempotent movement per variant, and mark reservation `CONSUMED`. Reservation protection remains until this transaction commits.
- **Promotions:** consume `OrderCompleted` to mark a reserved coupon `REDEEMED`.
- **Rewards:** consume `OrderCompleted` to redeem a reserved point (if used) and earn `floor(qualifying_merchandise_total / USD 1,000)` points; no query to Orders is required.
- **Checkout and Notifications:** consume `OrderCompleted` to mark Checkout `COMPLETED` and queue eligible order/invoice notifications. Notification failure does not undo order/payment.

Consumers are independent. Orders may complete while Inventory or Rewards is retrying. Each consumer must be idempotent; no global custom consumer-completion mask exists.

## 3.11 Failed and unknown payment

A maximum of three customer-initiated PaymentAttempts is allowed per PaymentIntent; every deliberate Pay action counts, regardless of the failure category. A repeat of the same action uses the same request idempotency key and returns the same attempt. Technical provider retries reuse the same PaymentAttempt and operation keys. Customer declines/insufficient funds do not extend the window. A retryable provider/system failure may extend the window by five minutes, capped at 30 minutes from PaymentIntent activation (initial window 10 minutes from activation after all Checkout bindings are committed). After the third attempt has definitively failed, or the window closes with no in-flight/unknown operation, Payments may declare terminal non-capture. If the window closes with no attempt, Payments marks the Intent `FAILED` (`NO_ATTEMPT_WINDOW_EXPIRED`) and publishes terminal failure without a provider lookup; a `CREATED` attempt is also safe to close because provider I/O has not started. `CANCELLED` is reserved for a verified pre-provider Confirm abort. An Order is cancelled and stock released only after the provider has definitively established non-capture/void; otherwise the payment remains unknown/protected.

For timeout/ambiguous authorization/capture/void, set PaymentIntent/Attempt to `UNKNOWN` or the corresponding pending state, block further customer attempts, and reconcile using stable provider references. Provider webhook and reconciliation may recover capture success even if the application failed before persisting it. After 30 minutes, escalate unresolved outcomes to manual reconciliation; never release stock merely because this operational limit elapsed. Only after Payments establishes definitive terminal non-capture/void does it publish `PaymentTerminalFailure`; Orders changes the Order to `CANCELLED` and publishes `OrderCancelled`. Inventory releases only after it consumes matching `OrderCancelled` with CheckoutId/OrderId/PaymentIntentId and terminal reason; Promotions and Rewards release their holds from that same fact and Checkout becomes `CANCELLED`. A contradictory late capture after terminal cancellation is a provider discrepancy and requires manual incident handling.

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-ORDER-001` | Create Order |
| `FR-ORDER-002` | Associate Customer |
| `FR-ORDER-003` | Store Purchased Variants |
| `FR-ORDER-004` | Preserve Historical Price |
| `FR-ORDER-005` | Preserve Historical Total |
| `FR-ORDER-006` | Preserve Historical Address |
| `FR-ORDER-007` | Pending Payment State |
| `FR-ORDER-008` | Completed State |
| `FR-ORDER-009` | Cancelled State |
| `FR-ORDER-010` | Valid State Transitions |
| `FR-ORDER-011` | View Order |
| `FR-ORDER-012` | List Order History |
| `FR-ORDER-013` | Protect Order Ownership |
| `FR-ORDER-014` | No Customer Cancellation After Confirm |
| `FR-ORDER-015` | State-Based Order Expiration |
| `FR-PAY-001` | Online Payment |
| `FR-PAY-002` | No COD |
| `FR-PAY-003` | Payment Abstraction |
| `FR-PAY-004` | Payment Attempt Record |
| `FR-PAY-005` | Payment States |
| `FR-PAY-006` | Start Payment |
| `FR-PAY-007` | Client Result Non-Authoritative |
| `FR-PAY-008` | Provider Confirmation Authoritative |
| `FR-PAY-009` | Successful Payment |
| `FR-PAY-010` | Failed Payment |
| `FR-PAY-011` | Payment Retry |
| `FR-PAY-012` | Maximum Payment Attempts |
| `FR-PAY-013` | Insufficient Funds Handling |
| `FR-PAY-014` | Retryable Provider Failure |
| `FR-PAY-015` | No Extension for Insufficient Funds |
| `FR-PAY-015A` | Bounded Payment Protection |
| `FR-PAY-016` | Unknown Payment Result |
| `FR-PAY-017` | Duplicate Provider Result |
| `FR-PAY-018` | Payment Window Expires Before Pay |
| `FR-PAY-019` | Recover Interrupted Pay Dispatch |
| `FR-PAY-020` | Serialize Pay Start Against Payment Expiry |
| `FR-PAY-021` | PaymentIntent Activation |
| `FR-COMP-001` | Verify Authoritative Capture |
| `FR-COMP-002` | Match Captured Payment to Purchase |
| `FR-COMP-003` | Do Not Repeat Full Order Validation After Authorization |
| `FR-COMP-004` | Decrease Physical Stock |
| `FR-COMP-005` | Release Reservation |
| `FR-COMP-006` | Complete Order Independently |
| `FR-COMP-007` | Award Reward Independently |
| `FR-COMP-008` | Generate Invoice |
| `FR-COMP-009` | Email Invoice |

## Database Design

## 5.9 Orders schema

Orders own durable purchase history. `customer_id`, `checkout_id`, `payment_attempt_id`, `coupon_redemption_id`, and `reward_redemption_id` are external IDs.

### `orders.orders`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `order_number` | varchar(32) | Required, unique; generated from an Orders-owned sequence; gaps allowed |
| `checkout_id` | uuid | Required external Checkout ID, unique; one Order per Checkout |
| `customer_id` | uuid | Required external Accounts User ID |
| `payment_intent_id` | uuid | Nullable external Payments PaymentIntent ID; unique when set; bound before provider payment starts |
| `payment_attempt_id` | uuid | Nullable external Payments Attempt ID; unique when set; populated on successful capture |
| `status` | varchar(20) | `PENDING_PAYMENT`, `COMPLETED`, `CANCELLED` |
| `subtotal` | numeric(18,2) | Required, >= 0 USD |
| `discount_total` | numeric(18,2) | Required, >= 0 and <= subtotal - 0.01 USD |
| `grand_total` | numeric(18,2) | Required, > 0; equals subtotal - discount_total |
| `qualifying_merchandise_total` | numeric(18,2) | Required; immutable net merchandise amount used for reward earning; equals grand_total in v1 (no tax/fulfillment charges) |
| `currency_code` | char(3) | Required, `USD` |
| `discount_type` | varchar(12) | `NONE`, `COUPON`, `REWARD` |
| `discount_code_snapshot` | varchar(80) | Nullable coupon code snapshot |
| `coupon_redemption_id` | uuid | Nullable external Promotions redemption ID |
| `reward_redemption_id` | uuid | Nullable external Rewards redemption ID |
| `customer_name_snapshot` | varchar(200) | Required |
| `customer_email_snapshot` | varchar(320) | Required; invoice/notification delivery snapshot |
| `recipient_name_snapshot` | varchar(160) | Required |
| `contact_phone_snapshot` | varchar(16) | Nullable, E.164 |
| `address_line1_snapshot` | varchar(200) | Required |
| `address_line2_snapshot` | varchar(200) | Nullable |
| `city_snapshot` | varchar(100) | Required |
| `region_snapshot` | varchar(100) | Nullable |
| `postal_code_snapshot` | varchar(30) | Nullable |
| `country_code_snapshot` | char(2) | Required ISO 3166-1 alpha-2 |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |
| `completed_at` | timestamptz | Nullable |
| `cancelled_at` | timestamptz | Nullable |
| `cancellation_reason` | varchar(300) | Nullable |
| `personal_data_anonymized_at` | timestamptz | Nullable; records approved privacy anonymization |

Checks: `discount_type` and redemption references must agree; coupon and reward redemption cannot both be set. On creation, Orders copies the customer/address/item/price snapshots from Checkout; subsequent Catalog/Accounts edits do not change them. The only permitted post-creation snapshot mutation is approved personal-data anonymization when account-deletion/retention policy requires it. `PENDING_PAYMENT` becomes `COMPLETED` only after authoritative capture; it becomes `CANCELLED` only after definitive terminal non-capture/void or a confirmed pre-provider confirmation abort. An unknown payment never cancels the Order. When the PaymentIntent is created, Checkout binds its ID to the Order using an idempotent Orders operation before any provider attempt. `OrderCompleted` carries the immutable `qualifying_merchandise_total` and currency so Rewards does not need to query Orders. `OrderCancelled` carries CheckoutId/OrderId and the terminal reason so Checkout, Inventory, Promotions, Rewards, and Notifications can react independently.

### `orders.order_items`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `order_id` | uuid | Required FK → `orders.id`, restrict delete |
| `product_id` | uuid | Required external Catalog Product ID |
| `variant_id` | uuid | Required external Catalog Variant ID |
| `product_name_snapshot` | varchar(200) | Required |
| `brand_name_snapshot` | varchar(120) | Nullable; brand name at purchase time |
| `model_name_snapshot` | varchar(120) | Nullable; product model name at purchase time |
| `model_number_snapshot` | varchar(120) | Nullable; product model number at purchase time |
| `variant_name_snapshot` | varchar(160) | Required |
| `sku_snapshot` | varchar(80) | Required |
| `option_values_snapshot` | jsonb | Required JSON object |
| `quantity` | integer | Required, positive |
| `unit_price` | numeric(18,2) | Required, > 0 USD |
| `line_subtotal` | numeric(18,2) | Required; quantity × unit_price |
| `allocated_discount` | numeric(18,2) | Required, default 0, between 0 and line_subtotal |
| `line_total` | numeric(18,2) | Required; line_subtotal - allocated_discount |

Unique (`order_id`, `variant_id`). Allocated discounts sum to `orders.discount_total`; line totals sum to `orders.grand_total`. These aggregate checks run in the Orders transaction. Also validate `sum(order_items.line_subtotal) = orders.subtotal`, `sum(order_items.allocated_discount) = orders.discount_total`, and `sum(order_items.line_total) = orders.grand_total`; the Order's `qualifying_merchandise_total` equals its net merchandise `grand_total` in v1. Fixed/percentage discounts apply only to eligible lines. Allocate the final rounded discount total across eligible lines using the largest-remainder method: calculate each line's proportional share, assign whole cents by flooring, then distribute remaining cents by descending fractional remainder with `variant_id` ascending as the tie-breaker. This guarantees line allocations sum exactly to the header discount and never exceed eligible line subtotals. No tax/delivery-charge columns in v1.

### `orders.invoices`

One invoice row per completed Order. The invoice row is created idempotently in the same Orders transaction that marks the Order completed. PDF generation/storage is a separate recoverable external effect.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `order_id` | uuid | Required FK → `orders.id`, unique |
| `invoice_number` | varchar(32) | Required, unique; generated from Orders-owned invoice sequence |
| `issued_at` | timestamptz | Required |
| `currency_code` | char(3) | Required, `USD` |
| `subtotal` | numeric(18,2) | Required |
| `discount_total` | numeric(18,2) | Required |
| `grand_total` | numeric(18,2) | Required |
| `bill_to_name` | varchar(200) | Required immutable snapshot |
| `bill_to_email` | varchar(320) | Required immutable snapshot, subject to legal anonymization policy |
| `bill_to_address` | jsonb | Required immutable address object snapshot |
| `pdf_status` | varchar(16) | `PENDING`, `READY`, `FAILED` |
| `pdf_storage_key` | varchar(500) | Nullable; populated when PDF storage succeeds |
| `pdf_generated_at` | timestamptz | Nullable |
| `created_at` | timestamptz | Required |
| `personal_data_anonymized_at` | timestamptz | Nullable |

Checks: `subtotal >= 0`, `discount_total >= 0`, `discount_total <= subtotal - 0.01`, `grand_total > 0`, and `grand_total = subtotal - discount_total`; invoice currency is `USD`. These values must exactly match the completed Order. Invoice number sequence gaps are allowed; uniqueness is mandatory. The PDF is generated from immutable invoice data and stored outside PostgreSQL. Use a deterministic storage key derived from InvoiceId so a retry can overwrite/reconcile the same object. `READY` requires a storage key and generation timestamp. After three automatic `GenerateInvoicePdf` consumer attempts fail, a fault handler marks `pdf_status = FAILED`; an operator/scheduled replay retries the same InvoiceId/storage key. Email the invoice only after `pdf_status = READY`. Retention/anonymization follows applicable accounting/privacy law.

### `orders.order_status_history`

Append-only status transition history.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `order_id` | uuid | FK → `orders.id` |
| `from_status` | varchar(20) | Nullable for initial creation |
| `to_status` | varchar(20) | Required |
| `actor_user_id` | uuid | Nullable external Accounts User ID; null for system transition |
| `reason` | varchar(300) | Nullable |
| `source_event_id` | uuid | Nullable MassTransit/message source ID for deduplication/audit |
| `occurred_at` | timestamptz | Required |

Order transitions are guarded atomically. Administrators may inspect Orders and perform only explicitly permitted non-financial corrections; they cannot set `COMPLETED`, declare payment success, or cancel a PaymentIntent-backed Order directly. Cancellation must follow Payments' authoritative terminal non-capture/void fact and the `OrderCancelled` flow. `PaymentCaptured` completes an Order only when CheckoutId, OrderId, PaymentIntentId, PaymentAttemptId, captured amount, currency, and provider identity match the pending Order/PaymentIntent. `source_event_id` is unique when supplied so one source event cannot create duplicate transition history. Duplicate deliveries cannot create another invoice or completion history row. Orders may complete independently of Inventory consumption; Inventory reservation remains protective until its own transaction commits. In the same Orders transaction, mark the Order `COMPLETED`, create its unique Invoice, append status history, and publish `OrderCompleted` through Consumer Outbox with `qualifying_merchandise_total`. On definitive non-capture/void or an authorized no-provider confirmation abort, Orders marks the Order `CANCELLED`, appends history, and publishes `OrderCancelled`. A contradictory late capture after a terminal cancellation is a payment-provider discrepancy and must be escalated; never silently ignore it.

Indexes: unique order number and checkout ID; (`customer_id`, `created_at DESC`); (`status`, `created_at`); unique invoice order and invoice number; history (`order_id`, `occurred_at`).

## 5.10 Payments schema

Payments owns provider operations and their authoritative status. `order_id` and `customer_id` are external IDs; no FK to Orders or Accounts. `payment_intents` is the per-Order payment aggregate; `payment_attempts` records each customer-initiated attempt.

### `payments.payment_intents`

One PaymentIntent per Order. It owns the full payment lifecycle, amount/currency, customer-attempt limit, and payment-protection window. It is not a provider object; provider-specific references live on PaymentAttempts. Creation during Checkout Confirm starts in `AWAITING_ACTIVATION`; no payment window is running and no Pay attempt is allowed yet. Checkout first binds the Intent to Inventory and Orders, commits with `status = CONFIRMED` and `confirmation_stage = PAYMENT_ACTIVATION_PENDING`, then publishes `ActivatePaymentIntent` through its Bus Outbox. Payments validates the message's CheckoutId/OrderId/PaymentIntentId against its own row, changes `AWAITING_ACTIVATION` to `READY`, and starts the 10-minute payment window using its database clock. It sets the 30-minute maximum escalation timestamp at the same time. This prevents an Intent from expiring or publishing terminal failure while its Inventory/Orders bindings are still being completed. Activation is idempotent: a repeated message for an already activated Intent returns the existing window and does not reset it. Payments publishes `PaymentIntentActivated` in the same transaction that changes the Intent to `READY` and stores the MassTransit expiry schedule request. The event carries CheckoutId, OrderId, PaymentIntentId, `payment_window_started_at`, `payment_window_expires_at`, and currency. Checkout validates all identifiers and advances its stage only from `PAYMENT_ACTIVATION_PENDING` to `READY_FOR_PAYMENT`; duplicates are no-ops.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `order_id` | uuid | Required external Orders ID, unique |
| `checkout_id` | uuid | Required external Checkout ID, unique |
| `customer_id` | uuid | Required external Accounts User ID |
| `idempotency_key` | varchar(200) | Required, unique; stable CreatePaymentIntent key derived from OrderId |
| `status` | varchar(24) | `AWAITING_ACTIVATION`, `READY`, `IN_PROGRESS`, `AUTHORIZED`, `CAPTURE_PENDING`, `SUCCEEDED`, `RETRY_ALLOWED`, `UNKNOWN`, `FAILED`, `VOID_PENDING`, `VOIDED`, `CANCELLED`, `MANUAL_REVIEW` |
| `terminal_reason` | varchar(48) | Nullable; required for `FAILED`, `VOIDED`, `CANCELLED`, or `MANUAL_REVIEW`; e.g. `NO_ATTEMPT_WINDOW_EXPIRED`, `ATTEMPTS_EXHAUSTED`, `PROVIDER_NON_CAPTURE`, `PROVIDER_VOID_CONFIRMED`, `CHECKOUT_CONFIRMATION_ABORTED`, `UNRESOLVED_PROVIDER_DISCREPANCY`, `MANUAL_RECONCILIATION_TIMEOUT` |
| `amount` | numeric(18,2) | Required, > 0 USD; immutable for this intent |
| `currency_code` | char(3) | Required, `USD` |
| `payment_window_started_at` | timestamptz | Nullable while `AWAITING_ACTIVATION`; set by Payments when Checkout's committed activation fact is consumed |
| `payment_window_expires_at` | timestamptz | Nullable while `AWAITING_ACTIVATION`; after activation starts at payment-window start + 10 minutes; provider/system transient failures may extend by five minutes, capped at 30 minutes from activation |
| `payment_protection_max_until` | timestamptz | Nullable while `AWAITING_ACTIVATION`; after activation, fixed 30-minute escalation boundary; not permission to release unknown-payment stock |
| `manual_review_started_at` | timestamptz | Nullable; set once when an unresolved Intent first enters `MANUAL_REVIEW`; retained after resolution for audit |
| `last_failure_category` | varchar(32) | Nullable; last classified failure |
| `version` | bigint | Required concurrency token |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

Unique `order_id` and `checkout_id` guarantee one Intent per purchase. `AWAITING_ACTIVATION` requires null payment-window timestamps and zero PaymentAttempts; `READY` and all subsequent states require non-null `payment_window_started_at`, `payment_window_expires_at`, and `payment_protection_max_until`. Entering `MANUAL_REVIEW` requires `manual_review_started_at`; set it once and retain it if the Intent later resolves. A PaymentAttempt cannot be created while the Intent is `AWAITING_ACTIVATION`. Serialize changes to this row using a row lock or optimistic version check. Enforce a maximum of three customer-initiated PaymentAttempt rows per Intent by assigning the next `attempt_number` under this lock; every deliberate customer payment action counts, regardless of failure category. A repeated request with the same customer request idempotency key returns the same attempt. Technical provider retries reuse the same PaymentAttempt and operation idempotency keys; they do not create another customer attempt. `UNKNOWN`, pending authorization/capture, or pending void blocks a new customer attempt. A definitive decline/failure may allow another attempt if fewer than three attempts have started and the payment window remains open. A newly created `CREATED` attempt is dispatched using a stable `StartPaymentAttempt` command; the command and a MassTransit dispatch-recovery schedule are requested through Payments Bus Outbox in the same transaction as the attempt. The customer Pay operation and the payment-window expiry handler serialize by locking the same PaymentIntent row. Before calling the provider, the start handler locks/rechecks the Intent, verifies that its window is open and no other attempt is pending/unknown, then persists `AUTHORIZATION_PENDING`, `authorization_requested_at`, and `next_reconciliation_at` in a short Payments transaction; it commits before calling the provider. If expiry wins the row lock, the Intent becomes terminal and no provider call starts; if dispatch wins, expiry observes a pending operation and cannot release protection until reconciliation. If the process stops before or during the provider call, reconciliation queries/retries using the same provider idempotency key. `CREATED` means no provider operation has been started; pending/unknown states mean the result must be reconciled, even if the request may not have reached the provider. At the 30-minute activation-relative boundary, unresolved provider state moves to `MANUAL_REVIEW` and sets `manual_review_started_at` once; reservation protection remains until a definitive non-captured/voided outcome is established. `MANUAL_REVIEW` is an operational review state, not proof of failure and not permission to release stock. Reconciliation continues until authoritative resolution; record the resolution in the final Intent/Attempt state and operational audit log. A PaymentIntent with no attempt may be set `CANCELLED` only for a verified Checkout confirmation abort before provider initiation; this is distinct from normal payment-window expiry. `ActivatePaymentIntent` starts the payment window only after Checkout has committed `CONFIRMED` and all Order/Inventory bindings. Payment-window activation/extension emits a schedule/reschedule request through Payments Bus Outbox for `ExpirePaymentWindow`; activation also schedules `PaymentProtectionEscalation` at `payment_protection_max_until`. MassTransit schedules each trigger under a stable identity derived from PaymentIntentId; terminal state makes the triggers no-ops or removes them. Every trigger rechecks the Intent under the same row lock used by Pay-start. The payment-window timestamp is the source of truth in `payment_intents`; the scheduled message is only a durable wake-up. Replacing/shortening/extending a window updates the Intent and emits the matching trigger update through the same Payments transaction/outbox. A stale trigger reads the latest timestamp and reschedules or exits; it never treats its originally scheduled time as authoritative.

PaymentIntent/Attempt lifecycle: creating the customer Pay action transactionally inserts a `CREATED` PaymentAttempt and sends `StartPaymentAttempt` through Payments Bus Outbox. Assign the next `attempt_number` while locking the PaymentIntent. The start handler and payment-window expiry handler lock the same Intent row, so only one can win the boundary race. The start handler verifies the window is still open and the Intent allows another attempt, changes the Attempt to `AUTHORIZATION_PENDING`, sets `authorization_requested_at` and a reconciliation due time, then commits before calling the provider. Provider calls never run inside the database transaction. Authorization success is verified and persisted before capture is requested; capture success moves Attempt and Intent to `SUCCEEDED`. A definitive authorization decline moves the Attempt to `FAILED` and the Intent to `RETRY_ALLOWED` while attempts/window remain; otherwise Intent becomes terminal `FAILED`. Ambiguous results use `UNKNOWN`/pending states and retain stock protection. An attempt still in `CREATED` at payment-window expiry has not started provider I/O and can be closed without a provider lookup. If there are no attempts at expiry, Intent becomes `FAILED` with `NO_ATTEMPT_WINDOW_EXPIRED`. The expiry handler publishes `PaymentTerminalFailure` only after its terminal state commits. `CANCELLED` is reserved for a verified pre-provider Checkout confirmation abort; it is not used for ordinary payment-window expiry. `VOID_PENDING` remains protected until the provider confirms void/non-capture, then Intent/Attempt become `VOIDED` and terminal failure is published.

### `payments.payment_attempts`

One row per customer-initiated payment attempt. `attempt_number` is 1–3. Every new deliberate Pay action consumes one attempt. A network retry of the same action reuses `customer_request_idempotency_key`; a technical retry of the same provider operation reuses the same row and provider operation idempotency key. Neither kind of retry creates a new attempt.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `payment_intent_id` | uuid | Required FK → `payment_intents.id` |
| `attempt_number` | smallint | Required, 1–3; unique per PaymentIntent |
| `customer_request_idempotency_key` | varchar(200) | Required, unique per PaymentIntent; same client action/retry returns this attempt |
| `provider_code` | varchar(40) | Required configured provider identifier |
| `provider_account_reference` | varchar(120) | Required merchant/account scope; use a stable internal account code if provider has no public account ID |
| `payment_method_code` | varchar(40) | Required method code; no card number/CVV/PAN stored |
| `provider_payment_reference` | varchar(160) | Nullable; unique within provider/account when present |
| `provider_authorization_reference` | varchar(160) | Nullable |
| `provider_capture_reference` | varchar(160) | Nullable |
| `authorization_idempotency_key` | varchar(200) | Required; unique within provider/account |
| `capture_idempotency_key` | varchar(200) | Required; unique within provider/account |
| `void_idempotency_key` | varchar(200) | Required; unique within provider/account |
| `status` | varchar(24) | `CREATED`, `AUTHORIZATION_PENDING`, `AUTHORIZED`, `CAPTURE_PENDING`, `SUCCEEDED`, `FAILED`, `UNKNOWN`, `VOID_PENDING`, `VOIDED` |
| `failure_category` | varchar(32) | Nullable: `CUSTOMER_DECLINED`, `INSUFFICIENT_FUNDS`, `PROVIDER_TRANSIENT`, `PROVIDER_PERMANENT`, `CANCELLED`, `UNKNOWN` |
| `amount` | numeric(18,2) | Required, > 0 USD; must equal PaymentIntent amount |
| `currency_code` | char(3) | Required, `USD` |
| `provider_authorized_amount` | numeric(18,2) | Nullable actual amount reported by provider |
| `provider_authorized_currency_code` | char(3) | Nullable actual currency reported by provider |
| `provider_captured_amount` | numeric(18,2) | Nullable actual captured amount reported by provider |
| `provider_captured_currency_code` | char(3) | Nullable actual captured currency reported by provider |
| `requested_at` | timestamptz | Required; customer Pay action/attempt creation time |
| `authorization_requested_at` | timestamptz | Nullable; persisted immediately before the authorization provider call |
| `authorized_at` | timestamptz | Nullable |
| `capture_requested_at` | timestamptz | Nullable |
| `captured_at` | timestamptz | Nullable |
| `void_requested_at` | timestamptz | Nullable |
| `voided_at` | timestamptz | Nullable; authoritative provider void confirmation time |
| `failed_at` | timestamptz | Nullable |
| `unknown_since` | timestamptz | Nullable |
| `next_reconciliation_at` | timestamptz | Nullable; due time for MassTransit scheduled dispatch or reconciliation |
| `last_reconciled_at` | timestamptz | Nullable |
| `reconciliation_attempt_count` | integer | Required, default 0, non-negative; operational counter, not a retry loop |
| `last_provider_status` | varchar(120) | Nullable, sanitized |
| `version` | bigint | Required concurrency token |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

Constraints: unique (`payment_intent_id`, `attempt_number`); unique (`payment_intent_id`, `customer_request_idempotency_key`); unique operation idempotency keys scoped by provider/account; unique provider payment/authorization/capture references scoped by provider/account when non-null; at most one `SUCCEEDED` attempt per PaymentIntent via partial unique index. `AUTHORIZATION_PENDING` requires `authorization_requested_at`; `CAPTURE_PENDING` requires `capture_requested_at`; `VOID_PENDING` requires `void_requested_at`; `SUCCEEDED` requires `captured_at`, captured amount, captured currency, and provider capture reference. Provider-authorized/captured amount and currency must match the intent before proceeding/marking success. A mismatch is persisted as a provider discrepancy and moves the intent to manual review; it must not publish `PaymentCaptured`. Unknown/pending states block another customer attempt and reservation release. Never store PAN, CVV, full track data, provider API secrets, or raw authentication credentials.

### `payments.payment_provider_events`

Durable deduplication and processing record for authenticated provider webhooks/callbacks. This is provider-ingress state, not a custom message broker or MassTransit Inbox replacement.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `provider_code` | varchar(40) | Required |
| `provider_account_reference` | varchar(120) | Required merchant/account scope |
| `provider_event_id` | varchar(200) | Required stable provider event ID |
| `provider_event_type` | varchar(120) | Required provider event type |
| `payment_attempt_id` | uuid | Nullable FK → `payment_attempts.id`; null for unmatched events |
| `provider_payment_reference` | varchar(160) | Nullable |
| `payload_hash` | varchar(128) | Required SHA-256 or stronger digest |
| `sanitized_payload` | jsonb | Required object; no card data, secrets, or unnecessary PII |
| `signature_validated_at` | timestamptz | Required; set only after authenticity/signature validation |
| `processing_status` | varchar(16) | `RECEIVED`, `PROCESSED`, `IGNORED`, `UNMATCHED`, `FAILED` |
| `received_at` | timestamptz | Required |
| `matched_at` | timestamptz | Nullable |
| `processed_at` | timestamptz | Nullable |
| `processing_error` | varchar(500) | Nullable, sanitized |
| `payload_conflict_count` | integer | Required, default 0, non-negative; count of duplicate provider event IDs received with a different payload hash |
| `last_conflicting_payload_hash` | varchar(128) | Nullable SHA-256 or stronger digest of the latest conflicting duplicate; never store its raw untrusted payload here |
| `last_payload_conflict_at` | timestamptz | Nullable; latest conflicting duplicate observation |

Unique (`provider_code`, `provider_account_reference`, `provider_event_id`). Require `payload_conflict_count = 0` to have all conflict fields null; when the count is positive, require both `last_conflicting_payload_hash` and `last_payload_conflict_at`. Persist the authenticated event and enqueue processing through Payments Bus Outbox in the same transaction. A duplicate provider event ID with the same payload hash is acknowledged without repeating the payment transition. If the same scoped event ID arrives with a different hash, retain the original event as canonical, increment `payload_conflict_count`, store the conflicting hash/time, do not process the conflicting payload, and raise an operational/security alert for provider investigation. Unmatched events remain stored and are matched when a corresponding PaymentAttempt/reference becomes available or during reconciliation. Transient consumer failures leave the event replayable through MassTransit; permanently invalid/unsupported authenticated events may be marked `IGNORED`/`FAILED` with a reason.

Payment and reservation protection policy:
- Confirm protects Inventory before any authorization/capture provider request. Reservation expiry cannot win after protection succeeds.
- Full purchase validation happens once before authorization. After authorization, verify authoritative attempt/order identity, amount, currency, and provider reference; do not repeat full Catalog validation.
- Initial payment window: 10 minutes from successful PaymentIntent activation after Checkout commits CONFIRMED and all identifier bindings are complete. A customer failure does not extend it. Up to three customer-initiated attempts are permitted in total; each new deliberate Pay action creates one PaymentAttempt. Technical retries reuse the same attempt. After the third attempt has definitively failed, or the window closes with no in-flight/unknown operation, Payments may publish terminal non-capture. If no PaymentAttempt was created before the payment window closes, Payments marks the Intent `FAILED` with terminal reason `NO_ATTEMPT_WINDOW_EXPIRED` and publishes `PaymentTerminalFailure`; no provider lookup is required because no provider operation was initiated. If an attempt remains `CREATED`, it has not started a provider operation and may be closed as failed at the deadline. Pending/unknown authorization, capture, or void must be reconciled before terminal failure.
- A retryable provider/system failure may extend the window by five minutes, capped at 30 minutes from payment-window activation. These values are configurable. The PaymentIntent alone owns the payment timer and its deadlines; Inventory stores only the protected state and bound identifiers, not a duplicate payment deadline. If the payment window expires with no pending/unknown provider operation, Payments publishes `PaymentTerminalFailure` after recording the authoritative terminal reason (no attempt, exhausted definitive declines, or confirmed void/non-capture). Orders publishes `OrderCancelled`, which drives Inventory/Promotion/Reward release. If any operation is pending/unknown, keep protection and move to manual reconciliation.
- `UNKNOWN`, `AUTHORIZATION_PENDING`, `CAPTURE_PENDING`, or `VOID_PENDING` blocks another customer attempt and blocks reservation release. Reconcile with the provider using the same stable references/idempotency key. If unresolved at the 30-minute operational limit, escalate for manual reconciliation; do not release inventory merely because the limit elapsed.
- On confirmed authorization, request capture only after the reservation is payment-protected and its bound OrderId/PaymentIntentId match. Capture runs outside a DB transaction. On confirmed capture, persist `SUCCEEDED` and publish `PaymentCaptured` in the same Payments transaction using Bus Outbox. The event includes CheckoutId, OrderId, PaymentIntentId, PaymentAttemptId, captured amount/currency, provider reference, and capture timestamp. Once a PaymentIntent reaches a definitive terminal non-captured/voided state, publish `PaymentTerminalFailure`; Orders consumes it and owns the `OrderCancelled` fact, which drives Inventory and discount-hold release. Any valid provider event contradicting a terminal state moves the intent to `MANUAL_REVIEW` and raises an operational discrepancy; it is not silently ignored.
- If authorization is confirmed but the payment cannot proceed, void it and wait for authoritative void/non-capture resolution before releasing protection. A capture that succeeded externally but was not persisted is recovered by webhook/reconciliation; never initiate a second charge blindly.
- `PaymentCaptured` consumers are independent. Orders may complete before Inventory consumes stock. Inventory holds the reservation until its own consume transaction completes.

Indexes: unique PaymentIntent order and Checkout; PaymentIntents by (`status`, `payment_window_expires_at`) for activated, non-terminal window expiry and by (`status`, `payment_protection_max_until`) for unresolved-payment escalation; unique (`payment_intent_id`, `attempt_number`) and customer request key; PaymentAttempts by (`status`, `next_reconciliation_at`) for `CREATED` dispatch recovery and pending/unknown reconciliation; unique provider/account operation idempotency keys and provider references; partial unique successful attempt per PaymentIntent; provider events unique (`provider_code`, `provider_account_reference`, `provider_event_id`), plus (`payment_attempt_id`) and (`processing_status`, `received_at`) for event matching/replay.

## Cross-Module Contracts and Failure Handling

- Confirm creates one pending Order and one PaymentIntent. Enforce one Order per Checkout and one PaymentIntent per Order.
- PaymentIntent activation starts only after Checkout commits `CONFIRMED`, Inventory is protected and bound, and Orders/Inventory identifiers are bound.
- A Pay action creates one PaymentAttempt using a customer-action idempotency key. Repeating the same action returns the same attempt; a new deliberate Pay action creates a new attempt.
- Payments performs provider authorization/capture outside DB transactions, validates provider identity/reference, Order/Attempt identity, amount, and currency, and persists authoritative capture plus `PaymentCaptured` atomically through Bus Outbox.
- Orders and Inventory consume `PaymentCaptured` independently. Orders completes the Order, creates the Invoice and publishes `OrderCompleted`; Inventory consumes stock and releases the reservation in its own transaction.
- Payments publishes `PaymentTerminalFailure` only after definitive non-capture/void or a verified unstarted-Intent cancellation. Orders marks the pending Order `CANCELLED` and publishes `OrderCancelled`. Inventory/Promotions/Rewards/Checkout react independently.
- Ambiguous provider outcomes remain protected and are reconciled. The 30-minute threshold escalates to manual review; it never releases stock by itself.

## Address and Invoice Requirements

### FR-ADDR-006A — Invoice Creation
The system shall generate an invoice for every successfully completed order.
