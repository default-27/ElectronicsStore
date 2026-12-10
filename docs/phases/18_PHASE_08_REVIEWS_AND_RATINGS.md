# Phase 08 — Reviews and Ratings

## Objective

Implement verified-purchase review eligibility, independent ratings, moderation, editing/deletion, and product rating summaries.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$testing-quality`, `$security-configuration`.

## Prerequisites

Phase 00 Platform Foundation, Phase 02 Catalog, and Phase 06 Orders.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Reviews | `reviews` / `ReviewsDbContext` |

## Approved Business Rules

## 1.15 Reviews and ratings

- A review/rating requires a verified purchase and completed order.
- Customer can create, edit, or delete review text; multiple eligible purchases may each support a review.
- Initial rule: one review per completed purchase of that product.
- Rating is separate from review text; customer may submit a rating without text.
- Review moderation states: `PENDING`, `APPROVED`, `REJECTED`, `HIDDEN`; customer deletion is represented by the soft-delete state `DELETED`.
- Administrators can moderate/hide/remove reviews. Edited reviews return to moderation.

## Use Cases and Workflows

## 3.12 Reviews and ratings

After a verified purchase reaches `COMPLETED`, customer may submit a rating and/or review. Rating is separate from review text. Customer may create/edit/delete review, with one review per completed purchase of that product. New or edited review goes through moderation (`PENDING`, `APPROVED`, `REJECTED`, `HIDDEN`). Authorized administrators can moderate/hide/remove.

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-REVIEW-001` | Verified Purchase |
| `FR-REVIEW-002` | Completed Order |
| `FR-REVIEW-003` | Multiple Eligible Reviews |
| `FR-REVIEW-004` | Create Review |
| `FR-REVIEW-005` | Edit Review |
| `FR-REVIEW-006` | Delete Review |
| `FR-REVIEW-007` | Automated Moderation |
| `FR-REVIEW-008` | Moderation State |
| `FR-REVIEW-009` | Admin Moderation |
| `FR-RATING-001` | Separate Rating |
| `FR-RATING-002` | Rating Eligibility |
| `FR-RATING-003` | Display Rating |

## Database Design

## 5.13 Reviews schema

### `reviews.reviews`

A rating is required; review text is optional. One review per completed purchase of a Product.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `customer_id` | uuid | Required external Accounts User ID |
| `order_id` | uuid | Required external Orders ID |
| `product_id` | uuid | Required external Catalog Product ID |
| `rating` | smallint | Required, 1–5 |
| `body_text` | varchar(5000) | Nullable |
| `status` | varchar(12) | `PENDING`, `APPROVED`, `REJECTED`, `HIDDEN`, `DELETED` |
| `moderation_note` | varchar(500) | Nullable |
| `moderated_by_user_id` | uuid | Nullable external Accounts User ID |
| `moderated_at` | timestamptz | Nullable |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |
| `deleted_at` | timestamptz | Nullable |

Unique (`order_id`, `product_id`, `customer_id`). Eligibility is verified with Orders before insertion by checking that this customer has a `COMPLETED` Order containing at least one variant of the Product. The review is Product-level, not Variant-level; if multiple variants of the Product appear in one Order, the customer still submits one review for that Order/Product. A customer edit returns the review to `PENDING`. User deletion is soft (`DELETED`) to preserve moderation/audit integrity.

### `reviews.product_rating_summaries`

Projection of approved reviews only; the `reviews` rows are the source of truth.

| Column | Type | Rules |
|---|---|---|
| `product_id` | uuid | PK; external Catalog Product ID |
| `rating_count` | bigint | Required, >= 0 |
| `rating_sum` | bigint | Required, >= 0 and <= rating_count × 5 |
| `updated_at` | timestamptz | Required |

Average rating is calculated as `rating_sum / rating_count` (null/0 display when count is zero); do not store a second independently updated average. Update the sum/count in the same Reviews transaction as approval, hiding, deletion, or rating edit. ProductId is external; Catalog is queried through its contract.

Indexes: (`product_id`, `status`, `created_at DESC`); unique purchase key.

## Cross-Module Contracts and Failure Handling

- Reviews verifies purchase eligibility through the Orders public contract; it does not query Orders tables.
- A customer may create one review per completed purchase of a product. Multiple eligible purchases may each have a review.
- Rating is independent of review text. A customer may submit a rating without review text.
- New and edited reviews enter moderation. Customer deletion is soft deletion.

