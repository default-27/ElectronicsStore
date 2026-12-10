# Shared Data and Quality Reference

## Database Topology
One PostgreSQL database. Each module owns its schema, DbContext, and migrations. No business tables in `public`.

| Schema | DbContext | Business tables |
|---|---|---|
| `accounts` | `AccountsDbContext` | users, roles, user_roles, user_sessions, verification_challenges, user_addresses |
| `catalog` | `CatalogDbContext` | brands, products, product_variants, categories, product_categories, product_media |
| `inventory` | `InventoryDbContext` | inventory_balances, stock_reservations, stock_reservation_items, inventory_movements |
| `cart` | `CartDbContext` | carts, cart_items |
| `checkout` | `CheckoutDbContext` | checkouts, checkout_items |
| `orders` | `OrdersDbContext` | orders, order_items, invoices, order_status_history |
| `payments` | `PaymentsDbContext` | payment_intents, payment_attempts, payment_provider_events |
| `promotions` | `PromotionsDbContext` | coupons, coupon_product_restrictions, coupon_category_restrictions, coupon_redemptions |
| `rewards` | `RewardsDbContext` | reward_accounts, reward_redemptions, reward_ledger_entries |
| `reviews` | `ReviewsDbContext` | reviews, product_rating_summaries |
| `notifications` | `NotificationsDbContext` | notification_preferences, notification_deliveries, stock_alert_subscriptions |
| `messaging` | MassTransit persistence mappings | Distinct framework-owned Inbox/Outbox table set per participating DbContext; no business tables. |

No `admin`, `product_types`, or `scheduling` schema/table. ProductType rules live in Catalog code. Database mapping and concurrency procedures are in `$efcore-postgresql`.

## Global Invariants
- DB identifiers `snake_case`; UUIDv7 IDs; UTC `timestamptz`; money `numeric(18,2)` USD; percentages `numeric(5,2)`; no float for money; midpoint-away-from-zero rounding to two decimals.
- Quantities use integer types. State values are `varchar` with named `CHECK` constraints, not PostgreSQL enums. JSONB is controlled and validated; no EAV.
- Inventory alone changes stock. Reserve/update/release all lines or none; stable lock order by VariantId. `reserved_quantity` equals active reservation-item totals.
- Inventory owns the fixed five-minute pre-Confirm deadline. Confirm and expiry serialize on the same reservation. Editing never extends the deadline.
- `PAYMENT_PROTECTED` never releases because of TTL, logout, deletion, process crash, payment-window expiry, or manual-review timeout. It must bind exact CheckoutId/OrderId/PaymentIntentId before provider I/O.
- Capture consumes physical and reserved stock, records one idempotent SALE movement per variant, and marks the reservation `CONSUMED` in one transaction. Definitive failure/void releases only through Payments → Orders `OrderCancelled` → Inventory. A pre-Order abort uses `CheckoutConfirmationAborted` only when no Order/Intent/provider operation exists.
- Checkout/reservation/discount/Order/PaymentIntent operations use stable business keys. Timeout is unknown, not failure. Retry/query with the same key.
- Purchase-time product/variant/SKU/price/discount/currency/address snapshots are immutable. Do not recalculate historical Orders from current module data.
- Rewards balance projection and append-only ledger update in one Rewards transaction. Coupon/reward holds are idempotent and release only on matching terminal facts.
- External calls occur outside DB transactions. Outbox/Inbox does not make external effects exactly-once; use provider idempotency and reconciliation. Notification failure does not roll back business state.

## Security and Non-Functional Targets
- Use ASP.NET Core Authentication/Authorization/Rate Limiting middleware with the custom Accounts store; no ASP.NET Core Identity/Identity tables. Authorize `CUSTOMER`/`ADMIN` by role/policy and enforce resource ownership in the owning module.
- Rate-limit login, verification send/guess, and password-reset endpoints. Accounts persists the five-failed-login-per-account/15-minute rule and verification challenge attempts. Built-in in-process IP limits do not protect multiple API instances; add trusted edge/shared limiting before scale-out. Phone is unverified contact only, never an auth/recovery/notification channel.
- Production HTTPS. If cookie transport is selected, configure Secure/HttpOnly/SameSite, credentialed CORS as required, and CSRF protection. Do not log secrets, credentials, verification values, or unnecessary PII.
- Design for hundreds of concurrent active users. Initial p95: ordinary API ≤500 ms; search/filter ≤750 ms; DB-only checkout validation/reservation ≤1 s. Pagination default 20, maximum 50.
- Daily backups; initial RPO ≤24h, RTO ≤4h; restore tests. Structured security/operational logs retained 90 days initially.
- Support current Chrome, Edge, Firefox, Safari and responsive mobile/tablet/desktop layouts.

## Test Coverage
Every phase must test its requirements, constraints, state transitions, failures, and concurrency cases. Global stress cases include reservation contention; admin adjustment vs checkout; soft block vs reserve; deactivation vs Confirm; expiry vs Confirm; duplicate/contradictory webhooks; capture success then DB failure; session refresh vs revoke; logout variants; account deletion during payment; and concurrent cross-device edits. See `$testing-quality`.

## Open Configuration — Do Not Guess
Payment provider/method and webhook/idempotency/reconciliation behavior; Resend production sender domain/templates; tax/VAT jurisdiction and legal invoice rules; production deployment/availability/alerts; exact .NET/EF/Npgsql/PostgreSQL/RabbitMQ versions; RabbitMQ delayed-delivery mechanism; MassTransit v8 support/license decision before production after 2026-12-31; final ProductType JSON schemas/filter indexes; coupon administration UI/copy. V1 tax is not calculated; total is merchandise subtotal less discounts.
