# Phase 02 — Catalog and Product Management

## Objective

Implement product identity, brands, variants/SKUs, categories, JSONB specifications/options, media metadata, search, filtering, browsing, and Catalog administration.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`, `$external-provider-integration`.

## Prerequisites

Phase 00 Platform Foundation. Accounts may be implemented before or alongside Catalog; public browsing does not require an authenticated customer.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Catalog | `catalog` / `CatalogDbContext` |

## Approved Business Rules

## 1.9 Catalog rules

- Products are physical electronics.
- A Product represents the customer-facing product page/family. A ProductVariant represents one exact purchasable configuration and owns the SKU and current price.
- Every Published product has at least one variant. A product with no selectable options receives one default variant (for example, `Standard`).
- Cart, Checkout, Inventory, Orders, and Reviews identify the exact variant, not just the parent product.
- Categories are hierarchical. A product may belong to multiple categories. There is no globally primary category in version 1; `ProductCategories` has no `IsPrimary` field. Breadcrumbs use the category path through which the customer navigated when available.
- `ProductType` is a technical classification, separate from merchandising Category.
- `Products.Specifications` stores shared product specifications as controlled PostgreSQL JSONB.
- `ProductVariants.OptionValues` stores SKU-specific options as controlled PostgreSQL JSONB. The default variant uses `{}`.
- Catalog validates JSON keys, value types, required properties, normalized units, and ranges according to ProductType-specific rules. ProductType codes and their JSON validation rules are maintained in Catalog code; there is no ProductTypes or attribute-definition table in version 1.
- Do not use generic EAV attribute-definition/value tables in version 1.
- Brands are normalized in `catalog.Brands`; `Products.BrandId` is nullable for generic/unbranded products. Model name/number remains on Product.
- Product media metadata is stored in Catalog. Image binaries are stored outside PostgreSQL behind a storage abstraction (local storage in development; object storage in production).
- Product/variant deactivation is soft: it blocks future purchases and preserves historical order data. Draft/Published/Archived product lifecycle and Draft/Active/Archived variant lifecycle are separate from stock availability; exact enum names are finalized during physical design. A published product may contain an out-of-stock variant.
- No pre-orders. An out-of-stock variant cannot be purchased; customers may request an availability notification.

## 1.10 Price and currency

- Store currency for version 1 is USD (`USD`, ISO 4217).
- All Catalog prices, checkout totals, order totals, and payment attempts use USD. Variant prices are greater than zero; v1 does not support zero-payable/free orders, so discounts must leave at least USD 0.01 payable.
- No customer-selectable currency, multi-currency price list, or FX conversion in version 1. Tax/VAT calculation is not included until the store's operating jurisdiction and applicable rules are confirmed; v1 totals are merchandise subtotal less discount.
- Catalog owns the current variant price. Checkout, Orders, and Payments retain the appropriate price/total/currency snapshots.
- Money uses PostgreSQL `numeric(18,2)` and never floating-point types. The database stores USD explicitly on Checkout, Order, Invoice, PaymentIntent, and PaymentAttempt financial snapshots; Catalog prices use the one store-wide USD currency.
- The server is authoritative for price. A stale cart price is updated to the current price at checkout and requires customer acknowledgement. A price change during active checkout also requires explicit acknowledgement before Confirm.

## Use Cases and Workflows

## 3.4 Browse catalog and availability

Customer browses categories/search/filter/sort results, opens a product, selects a ProductVariant, and views that variant's SKU, current USD price, and availability. A variant with zero available stock cannot be purchased. Customer may register a back-in-stock alert. Notifications first persists the subscription, then checks current Inventory availability to close the subscription/stock-event race. Stock events are revalidated against current Inventory and Catalog eligibility before a delivery is queued. Back-in-stock alerts are delivered by email only.

## Product and Variant Deactivation

Catalog soft-deactivation blocks future purchases while preserving historical records. Confirm checks current Product and Variant eligibility through Catalog before Inventory protects the reservation. That read is the ordering point: if deactivation committed before the read, Confirm fails; if it commits after the read, the already in-flight Confirm may proceed. Later Confirm operations fail. Ordinary deactivation does not invalidate an already payment-protected purchase. Emergency recall/stop-sale after Confirm is outside V1.

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-CAT-001` | View Products |
| `FR-CAT-002` | Product Details |
| `FR-CAT-003` | Product Variants |
| `FR-CAT-004` | Variant SKU |
| `FR-CAT-005` | Variant Price |
| `FR-CAT-006` | Variant Stock |
| `FR-CAT-007` | Hierarchical Categories |
| `FR-CAT-008` | Multiple Category Membership |
| `FR-CAT-009` | Product-Type Attributes |
| `FR-CAT-010` | Attribute Filtering |
| `FR-CAT-011` | Search |
| `FR-CAT-012` | Sort |
| `FR-CAT-013` | Availability |
| `FR-CAT-014` | No Pre-Orders |
| `FR-CAT-015` | Notify When Available |
| `FR-CAT-016` | Product Deactivation Without Hard Deletion |
| `FR-CAT-017` | Deactivated Product Not Purchasable |
| `FR-ADMIN-PROD-001` | Create Product |
| `FR-ADMIN-PROD-002` | Update Product |
| `FR-ADMIN-PROD-003` | Manage Variants |
| `FR-ADMIN-PROD-004` | Publish Product |
| `FR-ADMIN-PROD-005` | Deactivate Product |
| `FR-ADMIN-PROD-006` | Manage Categories |

## Database Design

## 5.5 Catalog schema

`ProductType` is a code maintained by Catalog application code; **there is no `product_types` table in v1**. ProductType-specific JSONB schemas define allowed keys, types, required fields, units, and ranges. `Category` remains an independent merchandising taxonomy.

### `catalog.brands`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `name` | varchar(120) | Required canonical display name |
| `name_normalized` | varchar(120) | Required lower-case/trimmed; unique |
| `slug` | varchar(140) | Required, globally unique |
| `status` | varchar(12) | `ACTIVE`, `ARCHIVED` |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |
| `archived_at` | timestamptz | Nullable |

Referenced brands are archived, not hard-deleted. New products may only be assigned an `ACTIVE` brand. Existing product/order history remains valid if a brand is archived.

### `catalog.products`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `brand_id` | uuid | Nullable FK → `brands.id`, restrict delete |
| `product_type_code` | varchar(50) | Required; code validated by Catalog |
| `name` | varchar(200) | Required |
| `slug` | varchar(220) | Required, unique |
| `description` | text | Nullable |
| `model_name` | varchar(120) | Nullable |
| `model_number` | varchar(120) | Nullable |
| `specifications` | jsonb | Required object, default `{}` |
| `search_vector` | tsvector | Generated from name/description; GIN indexed |
| `status` | varchar(16) | `DRAFT`, `PUBLISHED`, `ARCHIVED` |
| `published_at` | timestamptz | Nullable |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

A product must have at least one `ACTIVE` variant before it can become `PUBLISHED`; enforce this in the Catalog transaction that publishes the product (it is a cross-row rule). `ARCHIVED` is a soft deactivation that blocks future checkout but does not alter historical orders or already payment-protected purchases. A published product can contain an archived or out-of-stock variant. `specifications` must be a JSON object validated against the code-managed ProductType schema.

### `catalog.product_variants`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `product_id` | uuid | Required FK → `products.id`, restrict delete |
| `sku` | varchar(80) | Required, uppercase/trimmed, globally unique in this store |
| `display_name` | varchar(160) | Required, e.g. `Standard` or `16GB / 512GB / Silver` |
| `option_values` | jsonb | Required JSON object, default `{}` |
| `price` | numeric(18,2) | Required, greater than 0 USD |
| `max_per_checkout_quantity` | smallint | Required, default 5, greater than 0; Catalog/admin-configurable per variant |
| `status` | varchar(16) | `DRAFT`, `ACTIVE`, `ARCHIVED` |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

Constraints: unique `sku`; unique (`product_id`, `option_values`) so an option combination cannot be duplicated; unique (`product_id`, `id`) as the target of the composite ProductMedia FK; `jsonb_typeof(option_values) = 'object'`. Archived SKUs/option combinations remain reserved and cannot be reused. A product with no selectable options has one default variant with `option_values = {}`. Cart, Checkout, Inventory, Orders, and Reviews identify the exact VariantId. Checkout validates quantity against this variant's `max_per_checkout_quantity`; Inventory independently enforces stock availability.

### `catalog.categories`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `parent_category_id` | uuid | Nullable self-FK → `categories.id`, restrict delete |
| `name` | varchar(120) | Required |
| `slug` | varchar(140) | Required, globally unique |
| `description` | text | Nullable |
| `display_order` | integer | Required, default 0 |
| `status` | varchar(16) | `ACTIVE`, `HIDDEN`, `ARCHIVED` |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

Category parent changes must reject cycles. Category hierarchy is managed by Catalog; Products can belong to multiple categories. There is no primary category.

### `catalog.product_categories`

| Column | Type | Rules |
|---|---|---|
| `product_id` | uuid | FK → `products.id`, cascade only for an unreferenced draft hard-delete |
| `category_id` | uuid | FK → `categories.id`, restrict |
| `created_at` | timestamptz | Required |

PK: (`product_id`, `category_id`). No `is_primary` column. Category breadcrumb follows the navigation path used by the customer when available.

### `catalog.product_media`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `product_id` | uuid | Required FK → `products.id` |
| `variant_id` | uuid | Nullable; if set, must belong to `product_id` |
| `storage_key` | varchar(500) | Required, unique object-storage key |
| `mime_type` | varchar(100) | Required; allowlisted image MIME type |
| `file_size_bytes` | bigint | Required, positive; maximum enforced by Catalog upload validation |
| `alt_text` | varchar(300) | Nullable |
| `display_order` | integer | Required, >= 0, default 0 |
| `is_primary` | boolean | Required, default false |
| `status` | varchar(20) | `PENDING_UPLOAD`, `ACTIVE`, `DELETION_PENDING`, `DELETED` |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |
| `deleted_at` | timestamptz | Nullable |

`product_id` FK → `products.id`. For variant-specific media, enforce composite FK (`product_id`, `variant_id`) → `product_variants` (`product_id`, `id`). At most one active primary shared image per product and one active primary image per variant using separate partial unique indexes. When a new primary image upload has completed, one Catalog transaction demotes the previous active primary in that same scope and activates the new row as primary; keep the old primary unchanged if upload fails. Concurrent primary replacements serialize on the Product/Variant owner row and are also protected by the partial unique index. For a selected variant, use its variant-specific gallery when present; otherwise use the shared product gallery. The variant primary image takes precedence; otherwise use the shared primary image. Image binaries remain outside PostgreSQL. Create the row as `PENDING_UPLOAD` with a stable storage key before uploading; set `ACTIVE` only after object storage confirms the upload. If the upload succeeds but the database update fails, retry the same key and then activate the row. Failed uploads remain `PENDING_UPLOAD` for retry/cleanup and are never shown publicly. Deletion first becomes `DELETION_PENDING`; mark `DELETED` after object-storage deletion succeeds. Treat an already-missing object as deleted, retry idempotently, and do not lose the storage key before cleanup completes.

Catalog indexes:
- Unique normalized Brand name, Brand slug, Product slug, Variant SKU, Category slug, ProductVariant (`product_id`, `option_values`), and ProductMedia `storage_key`.
- Product (`status`, `created_at DESC`); Product Variant (`product_id`, `status`); Category (`parent_category_id`, `display_order`).
- GIN on `products.search_vector`.
- GIN on `products.specifications` and `product_variants.option_values` using `jsonb_path_ops` for containment filters. Add expression/B-tree indexes only for explicitly selected high-traffic scalar/range filter paths.
- ProductMedia (`product_id`, `variant_id`, `display_order`).

## Cross-Module Contracts and Failure Handling

- Catalog publishes variant/product lifecycle facts for Inventory balance initialization and Notifications stock-alert checks.
- Inventory availability is obtained through the Inventory public contract; Catalog does not query Inventory tables.
- Checkout requests the current purchase snapshot, including product/variant details, price, and category IDs plus ancestor IDs.
- ProductType codes and JSONB validation schemas are maintained in Catalog code. Version 1 has no ProductTypes or generic EAV tables.

