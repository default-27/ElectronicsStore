# Phase 09 — Administration and End-to-End Release

## Objective

Complete authorized administrative operations across the owning modules and verify the full customer purchase lifecycle, recovery behavior, security, performance, and production readiness.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`.

## Prerequisites

Phases 00–08. Administrative endpoints and operations are implemented in the module that owns the affected data.

## Modules and Ownership

| Area | Owning module |
|---|---|
| Product/category/variant management | Catalog |
| Inventory adjustment/history | Inventory |
| Customer/account administration | Accounts |
| Order inspection/permitted status changes | Orders |
| Review moderation | Reviews |
| Notification preferences/delivery inspection | Notifications |

There is no Admin schema or Admin DbContext.

## Approved Business Rules

## Use Cases and Workflows

## 3.14 Other administrative flows

Administrators may create/update/publish/deactivate products and variants, manage categories, view inventory and movement history, adjust stock using the soft-block procedure, view/deactivate customers, inspect orders, update permitted order status, and moderate reviews. Each operation is authorized and performed through the owning module.

## Functional Requirements

# 21. Administration

### FR-ADMIN-001 — Product Administration
Authorized administrators shall be able to manage products.

### FR-ADMIN-002 — Category Administration
Authorized administrators shall be able to manage categories/subcategories.

### FR-ADMIN-003 — Variant Administration
Authorized administrators shall be able to manage product variants.

### FR-ADMIN-004 — Inventory Administration
Authorized administrators shall be able to adjust inventory according to inventory rules.

### FR-ADMIN-005 — Inventory History
Authorized administrators shall be able to inspect inventory history.

### FR-ADMIN-006 — Customer Viewing
Authorized administrators shall be able to view permitted customer information.

### FR-ADMIN-007 — Customer Deactivation
Authorized administrators shall be able to deactivate customer accounts.

### FR-ADMIN-008 — View All Orders
Authorized administrators shall be able to view store orders.

### FR-ADMIN-009 — View Customer Orders
Authorized administrators shall be able to view customer order history.

### FR-ADMIN-010 — Update Order Status
Authorized administrators shall be able to perform permitted order-state changes.

### FR-ADMIN-011 — Review Moderation
Authorized administrators shall be able to moderate reviews.

---

## Cross-Module Contracts and Failure Handling

- Use ASP.NET Core Authorization middleware with the `ADMIN` role/policy for administrative endpoints; authorize every operation in its owning module and enforce resource-level rules in that module. Do not add ASP.NET Core Identity.
- Do not bypass module business rules for administrative changes.
- Stock adjustment requires a soft reservation block, zero reserved stock, an in-transaction recheck, a movement record, reason, and actor.
- Admin order changes must follow the allowed Orders state transitions; admin operations do not fabricate payment success or release protected stock.
- Preserve customer ownership checks, audit records, and immutable financial history.

