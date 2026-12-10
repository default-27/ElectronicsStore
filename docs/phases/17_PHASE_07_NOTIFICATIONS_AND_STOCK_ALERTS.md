# Phase 07 — Notifications and Stock Alerts

## Objective

Implement email preferences, durable email delivery records, retries, deduplication, and back-in-stock subscriptions.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`, `$external-provider-integration`, `$resend-sandbox-email`.

## Prerequisites

Phase 00 Platform Foundation and the business modules whose events trigger notifications. Provider selection and credentials are required for live delivery.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Notifications | `notifications` / `NotificationsDbContext` |

## Approved Business Rules

## 1.17 Notifications and stock alerts

- Deliver verification, password reset, welcome, order/invoice, payment, order-status, marketing, and back-in-stock notifications by email only.
- Phone numbers are not verified and are not a notification channel in Version 1.
- Marketing preferences/consent are customer-controlled and separate from essential verification/security messages.
- Non-critical notifications are asynchronous where appropriate, use bounded retries, and are duplicate-safe.
- Notification failure does not roll back a committed business operation by default.

## Resend Integration
Implement this section using `$resend-sandbox-email`. Resend SDK usage stays in `Notifications.Infrastructure`; Accounts, Orders, Payments, and other modules call Notifications contracts only. Phase 00 supplies the configuration keys and sandbox placeholders.

## Use Cases and Workflows

### Transactional Email

1. An owning module commits a business change and publishes its event through Bus Outbox.
2. Notifications consumes the event and creates a deduplicated delivery record.
3. Notifications selects the email template based on event type and customer preferences; essential transactional/security emails are not disabled by marketing preferences.
4. The provider call runs outside a database transaction using a stable provider idempotency key where supported.
5. Persist success or failure. Retry only eligible failures using the configured bounded policy.

### Back-in-Stock Alert

1. Customer subscribes to an unavailable Catalog variant using their account email.
2. Inventory publishes `StockAvailabilityIncreased` when the variant becomes reservable.
3. Notifications rechecks Catalog purchasability and current Inventory availability/block state through public contracts.
4. Notifications queues an email delivery.
5. Duplicate availability events do not create duplicate deliveries for the same active subscription/availability transition.

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-NOTIF-001` | Email Verification Notification |
| `FR-NOTIF-002` | Password Reset Notification |
| `FR-NOTIF-003` | Welcome Notification |
| `FR-NOTIF-004` | Order Confirmation |
| `FR-NOTIF-005` | Payment Notification |
| `FR-NOTIF-006` | Order Status Notification |
| `FR-NOTIF-008` | Marketing Notification Preferences |
| `FR-NOTIF-009` | Notification Failure Handling |
| `FR-NOTIF-010` | Controlled Retry |
| `FR-NOTIF-011` | Duplicate Notification Protection |

## Database Design

## 5.14 Notifications schema

### `notifications.notification_preferences`

Stores optional email preference/consent only. Essential verification/security and transactional email are always enabled; marketing email is opt-in.

| Column | Type | Rules |
|---|---|---|
| `customer_id` | uuid | External Accounts User ID |
| `notification_type` | varchar(40) | e.g. `MARKETING`, `BACK_IN_STOCK`, `ORDER_UPDATE`, `PAYMENT_UPDATE` |
| `enabled` | boolean | Required |
| `consent_updated_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

PK: (`customer_id`, `notification_type`). Absence of a preference row means optional marketing email is disabled; transactional email is enabled by default and cannot be opted out of through this table. Store explicit marketing opt-in/opt-out.

### `notifications.notification_deliveries`

One row per business event/recipient/email delivery. This is application delivery status, not a queue or replacement outbox.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `customer_id` | uuid | Nullable external Accounts User ID for system/administrator deliveries |
| `source_event_id` | uuid | Nullable source business event/message ID |
| `notification_type` | varchar(40) | Required |
| `recipient_email_snapshot_encrypted` | text | Required encrypted recipient email snapshot |
| `template_code` | varchar(80) | Required |
| `template_version` | varchar(40) | Required |
| `template_data` | jsonb | Required JSON object; no secrets/payment credentials |
| `idempotency_key` | varchar(220) | Required, unique; event + recipient + type |
| `status` | varchar(16) | `PENDING`, `SENT`, `FAILED`, `SUPPRESSED` |
| `attempt_count` | integer | Required, default 0; operational observation only, not retry scheduling |
| `last_attempt_at` | timestamptz | Nullable |
| `provider_message_id` | varchar(200) | Nullable |
| `last_error_code` | varchar(120) | Nullable, sanitized |
| `created_at` | timestamptz | Required |
| `sent_at` | timestamptz | Nullable |
| `updated_at` | timestamptz | Required |

Unique idempotency key. Create the delivery row and `SendNotification` command atomically using Notifications Consumer Outbox. The provider-send consumer performs the external call without holding a PostgreSQL transaction/row lock, then persists the result in a short transaction. Transient failures are thrown to MassTransit retry/redelivery; permanent failures are marked `FAILED`. After the configured three automatic consumer attempts are exhausted, a `Fault<SendNotification>` handler marks the same delivery `FAILED`; operator replay reopens the same delivery and reuses its idempotency key. Use the same provider idempotency key on every retry/replay. If a provider does not support idempotency, a crash after provider success and before local `SENT` persistence can cause a duplicate; exactly-once external delivery is not guaranteed. At send time, validate the customer's current email and applicable email preference through the Accounts/public application contract. If the email is no longer eligible, mark `SUPPRESSED`; otherwise use the encrypted recipient snapshot and stable provider idempotency key. Essential verification/security/transactional email is not disabled by marketing preferences.

### `notifications.stock_alert_subscriptions`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `customer_id` | uuid | Required external Accounts User ID |
| `variant_id` | uuid | Required external Catalog Variant ID |
| `status` | varchar(12) | `ACTIVE`, `QUEUED`, `NOTIFIED`, `FAILED`, `CANCELLED` |
| `notification_delivery_id` | uuid | Nullable FK → `notification_deliveries.id`, unique when set |
| `created_at` | timestamptz | Required |
| `queued_at` | timestamptz | Nullable |
| `notified_at` | timestamptz | Nullable; set after provider delivery succeeds |
| `cancelled_at` | timestamptz | Nullable |

One active/queued subscription per (`customer_id`, `variant_id`) via partial unique index. Back-in-stock delivery is email-only. To avoid a lost-wakeup race, Notifications first commits the subscription then queries Inventory's current available/unblocked state: if already reservable, it queues a delivery; otherwise it waits for `StockAvailabilityIncreased`. The event consumer also rechecks current Inventory and Catalog eligibility; if the Product is no longer PUBLISHED or the Variant is no longer ACTIVE, cancel the subscription and do not send a back-in-stock alert. A conditional subscription transition and unique delivery/idempotency constraints ensure only one delivery is queued if the post-insert check and stock event race. When available stock transitions from zero to positive, create one `notification_deliveries` row and set the subscription to `QUEUED` with its delivery ID in the same Notifications transaction. Set `NOTIFIED` only after the provider accepts the send; mark `FAILED` after terminal delivery failure. An operator replay reopens the same delivery/subscription; it does not create a second subscription or idempotency key. Repeated stock events cannot create duplicate deliveries for the subscription.

Indexes: deliveries (`status`, `created_at`); unique idempotency key; subscriptions (`variant_id`, `status`). MassTransit retry/redelivery owns retry scheduling; `notification_deliveries` does not have a custom next-attempt worker.

## Cross-Module Contracts and Failure Handling

- Consume committed account, order, payment, and stock availability events.
- Back-in-stock alerts are email-only.
- Essential security/verification notifications are separate from marketing consent.
- Persist delivery state and deduplication keys before dispatch. Use bounded retry and email-provider idempotency where available. Notification failure does not roll back the business transaction.

## Invoice Delivery Requirement

### FR-ADDR-006B — Email Invoice
The system shall send the completed order invoice to the customer by email.
