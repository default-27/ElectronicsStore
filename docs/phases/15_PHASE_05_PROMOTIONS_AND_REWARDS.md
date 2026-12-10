# Phase 05 — Coupons, Promotions, and Rewards

## Objective

Implement coupon definitions and restrictions, checkout-time coupon holds, reward point balances/ledger, checkout-time point holds, redemption, release, and point earning.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`.

## Prerequisites

Phase 00 Platform Foundation and Phases 01–04. Use `OrderCompleted` (with CheckoutId, OrderId, currency, and immutable qualifying merchandise total) and `OrderCancelled` (with CheckoutId, OrderId, terminal reason/source identity) contracts. Phase 06 implements their publishers.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Promotions | `promotions` / `PromotionsDbContext` |
| Rewards | `rewards` / `RewardsDbContext` |

## Approved Business Rules

## 1.16 Rewards and coupons

### Rewards

- Earn one point for every full USD 1,000 of an eligible completed order total.
- Examples: USD 999.99 → 0 points; USD 1,000 → 1 point; USD 2,500 → 2 points.
- Each point gives 5% off the full pre-discount merchandise subtotal of one future order in v1; all merchandise lines are eligible and there are no product/category exclusions.
- At most one point may be redeemed per order. Points do not expire in version 1.
- Points and coupons cannot be combined on the same order.
- Qualifying total is net merchandise total after coupon/reward discount and before any tax/fulfillment charges (none exist in v1); award `floor(qualifying_total / 1000 USD)` points. Use two-decimal monetary rounding, midpoint away from zero. Calculate a reward discount once against the full merchandise subtotal, round midpoint away from zero, then allocate to all lines by largest remainder; ties use ascending VariantId.

### Coupons

Coupon feature supports percentage/fixed discounts, expiry, minimum order amount, global/per-customer redemption limits, and optional product/category restrictions. Only one coupon may apply per Order; product and category restrictions are OR-matched, and the discount applies only to eligible lines. The minimum order amount is checked against the full pre-discount merchandise subtotal. A coupon discount is calculated only against eligible lines: product/category restrictions are OR-matched, and an empty restriction set means all products. Fixed discounts are capped at eligible subtotal minus USD 0.01; percentage discounts are calculated against eligible subtotal and capped by the optional maximum discount and eligible subtotal minus USD 0.01. Allocate rounded discounts by largest remainder, with VariantId ascending as the tie-breaker. Coupon and reward redemption are mutually exclusive for one order.

## Use Cases and Workflows

### Apply a Coupon

1. Customer selects a coupon during pre-Confirm checkout.
2. Promotions validates status, start/expiry, minimum subtotal, global/customer limits, and product/category restrictions.
3. At Confirm, Checkout requests a coupon hold using CheckoutId and the immutable checkout line/category snapshot.
4. Promotions reserves the coupon capacity and returns the hold result.
5. Checkout binds the hold to OrderId when the Order is created.
6. `OrderCompleted` changes the hold to `REDEEMED`; matching `OrderCancelled` or `CheckoutConfirmationAborted` releases it.

### Redeem a Reward Point

1. Customer selects one available reward point during pre-Confirm checkout.
2. Rewards validates the account balance and computes the discount as 5% of the full pre-discount merchandise subtotal.
3. At Confirm, Checkout requests a hold using CheckoutId.
4. Rewards reserves one point and returns the calculated discount.
5. Checkout binds the hold to OrderId when the Order is created.
6. `OrderCompleted` redeems the point and awards any newly earned points; matching cancellation/abort releases the hold.

A coupon and reward point cannot be combined on the same Order.

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-REWARD-001` | Earn One Point Per Full $1000 |
| `FR-REWARD-002` | Point Value |
| `FR-REWARD-003` | Retain Unused Points |
| `FR-REWARD-004` | Redeem Point |
| `FR-REWARD-005` | Point Usage Limit |
| `FR-COUPON-001` | Coupon Support |
| `FR-COUPON-002` | Validate Coupon |
| `FR-COUPON-003` | Apply Coupon |
| `FR-COUPON-004` | Coupon Rules |
| `FR-DISCOUNT-001` | Coupon/Point Exclusivity |

## Database Design

## 5.11 Promotions schema

### `promotions.coupons`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `code` | varchar(80) | Required display code |
| `code_normalized` | varchar(80) | Required upper-case/trimmed; unique |
| `discount_type` | varchar(12) | `FIXED` or `PERCENTAGE` |
| `discount_value` | numeric(18,2) | Required; fixed USD amount or percentage value |
| `maximum_discount_amount` | numeric(18,2) | Nullable USD cap for percentage coupon |
| `minimum_order_amount` | numeric(18,2) | Required, default 0 USD |
| `starts_at` | timestamptz | Required |
| `expires_at` | timestamptz | Required, greater than starts_at |
| `global_redemption_limit` | integer | Nullable; positive when set |
| `per_customer_redemption_limit` | integer | Nullable; positive when set |
| `status` | varchar(12) | `DRAFT`, `ACTIVE`, `DISABLED`, `EXPIRED` |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

For `FIXED`, `discount_value > 0`; for `PERCENTAGE`, value is > 0 and <= 100. A percentage maximum is optional. Coupon code comparison uses `code_normalized`.

### `promotions.coupon_product_restrictions`

| Column | Type | Rules |
|---|---|---|
| `coupon_id` | uuid | FK → `coupons.id` |
| `product_id` | uuid | External Catalog Product ID |

PK: (`coupon_id`, `product_id`).

### `promotions.coupon_category_restrictions`

| Column | Type | Rules |
|---|---|---|
| `coupon_id` | uuid | FK → `coupons.id` |
| `category_id` | uuid | External Catalog Category ID |

PK: (`coupon_id`, `category_id`).

If both restriction sets are empty, the coupon applies to all products. Otherwise a line is eligible when its ProductId matches a product restriction OR one of its `category_ids_snapshot` values matches a restricted CategoryId. `category_ids_snapshot` is supplied by Checkout from Catalog's public purchase snapshot and includes each assigned category and its ancestors; Promotions must not query Catalog tables. The minimum order amount is checked against the full pre-discount merchandise subtotal; the discount itself is allocated only across eligible line totals. Fixed discounts are capped at eligible subtotal minus USD 0.01. Percentage discounts are calculated against eligible subtotal, capped by `maximum_discount_amount` when configured, and capped at eligible subtotal minus USD 0.01. Reject a coupon if the eligible subtotal is zero or if the resulting rounded discount is zero. This preserves a payable order of at least USD 0.01 even when only part of the order is eligible.

### `promotions.coupon_redemptions`

One reservation/redemption per Checkout. It is created at Confirm and linked to the Order after Orders creates it.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `coupon_id` | uuid | Required FK → `coupons.id` |
| `checkout_id` | uuid | Required external Checkout ID, unique |
| `order_id` | uuid | Nullable external Orders ID; unique when set |
| `customer_id` | uuid | Required external Accounts User ID |
| `status` | varchar(12) | `RESERVED`, `REDEEMED`, `RELEASED` |
| `discount_amount` | numeric(18,2) | Required, > 0 USD; stored immutable discount snapshot |
| `reserved_at` | timestamptz | Required |
| `redeemed_at` | timestamptz | Nullable |
| `released_at` | timestamptz | Nullable |

One coupon per Checkout/Order. `RESERVED` requires `reserved_at` and null `redeemed_at`/`released_at`; `REDEEMED` requires `redeemed_at`; `RELEASED` requires `released_at`. Reserved and redeemed rows count against global/per-customer limits. Reserve inside a Promotions transaction while locking the Coupon row so concurrent reservations cannot exceed either limit. Bind `order_id` after Order creation; retry by CheckoutId returns the same redemption. Mark `REDEEMED` on `OrderCompleted`; mark `RELEASED` on `OrderCancelled`. A hold that succeeded before coupon expiry/disable remains valid for that Checkout and its Order. If the eligible discount rounds to zero, reject the coupon reservation. The row is retained for audit. A Checkout cannot reserve both coupon and reward point.

## 5.12 Rewards schema

### `rewards.reward_accounts`

One row per customer with a balance projection protected by a row lock. Create the zero-balance row lazily on the first Rewards read/reserve/earn operation using `INSERT ... ON CONFLICT DO NOTHING`; never require a cross-schema Accounts transaction at registration.

| Column | Type | Rules |
|---|---|---|
| `customer_id` | uuid | PK; external Accounts User ID |
| `available_points` | integer | Required, default 0, >= 0 |
| `reserved_points` | integer | Required, default 0, >= 0 |
| `version` | bigint | Required concurrency token |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

### `rewards.reward_redemptions`

One point reservation/redemption per Checkout. The record is linked to the Orders ID after Order creation.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `customer_id` | uuid | Required external Accounts User ID |
| `checkout_id` | uuid | Required external Checkout ID, unique |
| `order_id` | uuid | Nullable external Orders ID; unique when set |
| `points_reserved` | smallint | Required, exactly 1 |
| `discount_basis_amount` | numeric(18,2) | Required, > 0 USD; full merchandise subtotal snapshot (all lines eligible in v1) |
| `discount_rate` | numeric(5,2) | Required, 5.00 in v1 |
| `discount_amount` | numeric(18,2) | Required, > 0 and <= `discount_basis_amount - 0.01` USD; two-decimal result |
| `status` | varchar(12) | `RESERVED`, `REDEEMED`, `RELEASED` |
| `reserved_at` | timestamptz | Required |
| `redeemed_at` | timestamptz | Nullable |
| `released_at` | timestamptz | Nullable |

At most one point can be reserved per Checkout/Order. Reserve one available point at Confirm under a lock on the customer's RewardAccount; bind `order_id` after Order creation. `RESERVED` requires `reserved_at` and null `redeemed_at`/`released_at`; `REDEEMED` requires `redeemed_at`; `RELEASED` requires `released_at`. `discount_amount` must remain below the merchandise basis by at least USD 0.01 so a reward never creates a zero-payable Order. Successful OrderCompleted converts one reserved point to redeemed; definitive OrderCancelled releases it. Unknown payment retains the reservation. The same CheckoutId returns the prior reservation on retry.

### `rewards.reward_ledger_entries`

Append-only accounting ledger.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `customer_id` | uuid | Required external Accounts User ID |
| `order_id` | uuid | Nullable external Orders ID |
| `checkout_id` | uuid | Nullable external Checkout ID |
| `redemption_id` | uuid | Nullable FK → `reward_redemptions.id`; required for reserve/release/redeem entries |
| `entry_type` | varchar(24) | `EARN`, `RESERVE_REDEMPTION`, `RELEASE_REDEMPTION`, `REDEEM`, `ADMIN_ADJUSTMENT` |
| `available_points_delta` | integer | Required |
| `reserved_points_delta` | integer | Required |
| `idempotency_key` | varchar(200) | Required, unique |
| `note` | varchar(300) | Nullable |
| `actor_user_id` | uuid | Nullable external Accounts User ID |
| `created_at` | timestamptz | Required |

At least one points delta must be non-zero. Every account-balance change and its ledger row commit in the same Rewards transaction. Use unique idempotency keys based on CheckoutId/OrderId and entry type; the ledger row and reward-account projection update atomically. Delta semantics: `EARN` adds earned points to available (`available_points_delta > 0`, reserved delta 0, requires an OrderId); `RESERVE_REDEMPTION` moves exactly one point from available to reserved (-1, +1, requires CheckoutId and RedemptionId); `RELEASE_REDEMPTION` returns exactly one point (+1, -1, requires CheckoutId and RedemptionId); `REDEEM` consumes exactly one reserved point (0, -1, requires OrderId and RedemptionId); `ADMIN_ADJUSTMENT` changes available points only, requires a non-zero available delta, actor, and non-empty reason. Enforce these type-specific delta/identifier rules with `CHECK` constraints where possible and validate matching CheckoutId/OrderId/RedemptionId relationships in the Rewards transaction. An administrative debit must not reduce available points below zero.

Reward policy: Rewards consumes `OrderCompleted`, whose payload contains the immutable `qualifying_merchandise_total` and currency. It earns `floor(qualifying_merchandise_total / 1000 USD)` points without querying Orders. In the same transaction, redeem a previously reserved point (if present) and earn eligible points for the completed Order. `OrderCancelled` releases a reserved point. In v1, a point grants 5% off the full pre-discount merchandise subtotal of the next eligible Order; no product/category exclusions apply. Round the total discount once to two decimals, midpoint away from zero, then allocate it across all merchandise lines using the largest-remainder method and `variant_id` ascending as the deterministic tie-breaker. Do not reserve a point if the computed discount rounds to zero. Points do not expire. Rewards and coupons cannot be combined.

Indexes: ledger (`customer_id`, `created_at DESC`); unique ledger idempotency key; unique redemption `order_id`.

## Cross-Module Contracts and Failure Handling

- Checkout calls Promotions or Rewards through MassTransit request/response to reserve one eligible discount hold, keyed by CheckoutId. A coupon and reward point cannot be combined.
- Checkout provides immutable subtotal, line allocation inputs, product IDs, and category IDs/ancestor IDs from its Confirm snapshot. Promotions does not query Catalog.
- Bind a successful hold to OrderId when the Order is created.
- Promotions and Rewards consume `OrderCompleted` to redeem their holds. They consume matching `OrderCancelled` or `CheckoutConfirmationAborted` to release holds.
- Rewards consumes the qualifying merchandise total carried by `OrderCompleted`; it does not query Orders.

