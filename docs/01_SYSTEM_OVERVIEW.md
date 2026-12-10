# System Overview

## Product and Technology
Single-store modular-monolith e-commerce application for physical electronics.

| Area | Approved technology/decision |
|---|---|
| Frontend | ReactJS; UI/router/state/test libraries are not yet selected. |
| Backend | ASP.NET Core Web API in C#; exact .NET target version is not yet pinned. |
| API security | ASP.NET Core built-in Authentication, Authorization, and Rate Limiting middleware; custom Accounts persistence/session management; no ASP.NET Core Identity. Credential handler/transport remains to be selected. |
| Data access | EF Core with the Npgsql PostgreSQL provider. |
| Database | One PostgreSQL database; one schema, DbContext, and migration stream per business module. |
| Messaging | MassTransit 8.5.12 (free Apache-2.0 v8 line); EF Core Bus Outbox and Consumer Outbox/Inbox. In-Memory now; RabbitMQ later. |
| Email | Official Resend .NET SDK in Notifications.Infrastructure; sandbox in development. |
| Product media | Storage abstraction; local storage for development and object storage for production. Provider not selected. |
| Tests | Unit, PostgreSQL integration, API, MassTransit consumer, frontend, failure, and concurrency tests. Exact test-runner packages are not selected. |

MassTransit v8 support ends 2026-12-31; reassess support/licensing before production after that date. Do not silently move to v9 or paid functionality.

## Version 1 Scope
**Includes:** customer/admin identity, email verification, sessions, optional unverified profile phone, addresses; catalog, brands, categories, variants, product media metadata; stock, reservations and movements; shared cart and checkout; online payment, orders and invoices; coupons, rewards, reviews, ratings, email notifications, back-in-stock email alerts, and administration.

**Excludes:** marketplace/third-party sellers, commissions/payouts, digital products/services/subscriptions, pre-orders, cash on delivery, delivery providers/drivers/tracking, returns/refunds, multi-currency/FX, SMS/phone-message delivery, and separate NoSQL storage. Future fulfillment and returns/refunds remain separate from purchase/payment lifecycle.

## Actors and External Systems
| Actor/system | Responsibility |
|---|---|
| Customer | Register, verify email, authenticate, browse, manage shared cart, checkout, pay, view orders, review purchases, manage email preferences. |
| Administrator | Manage catalog, inventory, customers, orders, and reviews through their owning modules. |
| Resend | Email provider; use sandbox sender/recipient during development. A verified sending domain is required for real customer delivery. |
| Payment provider | Online authorization/capture and authoritative server-side results; provider not selected. |
| Object storage | Product image binaries; provider not selected. Metadata remains in Catalog. |

Internal application state is authoritative for business records. Providers are authoritative only for operations they perform.

## Modules and Ownership
| Module | Owns |
|---|---|
| Accounts & Identity | Users, credentials, roles, email verification, sessions, profile/contact details, addresses, account lifecycle. |
| Catalog | Products, variants/SKUs, current prices, ProductType rules, JSONB specifications/options, brands, categories, media metadata. |
| Inventory | Physical/reserved stock, reservations, movements, stock adjustments, reservation blocks. |
| Cart | Shared customer cart and cart items. |
| Checkout | Checkout snapshot, pre-Confirm editing, pricing acknowledgement, reservation/confirmation coordination. |
| Orders | Order lifecycle, purchase snapshots, order history, invoices. |
| Payments | PaymentIntents/Attempts, provider operations, callbacks, authorization/capture, reconciliation. |
| Promotions | Coupons, eligibility, reservations, redemption. |
| Rewards | Point balance, ledger, earning, redemption. |
| Reviews | Verified-purchase reviews, ratings, moderation. |
| Notifications | Email preferences/deliveries and back-in-stock email alerts. |

Administration is implemented by the module that owns the affected data; there is no Admin business schema.
