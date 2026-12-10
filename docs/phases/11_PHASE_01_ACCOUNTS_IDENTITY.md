# Phase 01 — Accounts, Identity, Sessions, and Addresses

## Objective

Implement customer/admin identity, registration and verification, authentication, device sessions, profile management, addresses, and account deletion/deactivation.


## Required Skills
Invoke: `$modular-clean-architecture-dotnet`, `$aspnetcore-web-api`, `$react-frontend`, `$efcore-postgresql`, `$masstransit-reliable-messaging`, `$testing-quality`, `$security-configuration`.

## Prerequisites

Phase 00 Repository and Infrastructure Scaffold. Phase 00 creates structure only; this phase begins business implementation. Reuse the existing project/module skeleton and do not recreate the solution.

## Modules and Ownership

| Module | Schema / DbContext |
|---|---|
| Accounts & Identity | `accounts` / `AccountsDbContext` |

## Authentication, Authorization, and Rate-Limit Requirements

- Accounts owns credential verification, principal construction, role loading, device-session creation/refresh/revocation, and current-session validation. The principal contains stable UserId, `user_session_id`, and database-derived `CUSTOMER`/`ADMIN` claims; never accept identity or roles from client input.
- Revalidate user and session state on every authenticated request. Reject expired/revoked sessions and suspended/deleted users. Role changes must invalidate stale role claims by revoking affected sessions or an equivalent immediate mechanism.
- Apply named IP/endpoint rate-limit policies to login, verification send/guess, and password-reset request/submit endpoints. Rejections return HTTP 429 with retry information. Keep thresholds configurable; do not invent numeric policies not specified by the project.
- Independently enforce five failed logins per account per 15-minute window using concurrency-safe persistence. Success clears the active window. Verification guesses use persisted challenge attempt limits. Do not permanently lock an account solely because its email is known.
- Built-in in-process rate limiting protects only one API process. Multi-instance IP protection requires a trusted edge/reverse-proxy limiter or an approved distributed limiter; trust forwarded IP information only from configured proxies.
- Short-lived credential transport/handler (cookie vs bearer) is intentionally undecided. Do not implement credential issuance/validation until the user approves it. Preserve the 30-minute short credential, 30-day DB-backed device session, `/refresh` rules, and immediate revocation contract.

## Approved Business Rules

## 1.6 Account and identity rules

### Identity and roles

- Customers and administrators use the same `Users` identity model. Roles are separate and many-to-many; seed `CUSTOMER` and `ADMIN`. Administration is implemented by the owning business modules.
- Account deletion retains the anonymized Users row and its identifier; historical orders are not reassigned to a shared system user.

### Email

- Email is mandatory and unique.
- First name and last name are required at registration.
- A new account starts with an unverified email and cannot log in until email verification succeeds.
- A verified email is sufficient to use the system; a phone is not required; any stored phone is unverified contact data only.
- A changed email must be verified before it becomes the account's verified email.
- Initial account-change limit: at most one email change per 24 hours (configurable).

### Phone

- Phone is optional.
- An account has zero or one active phone number.
- Phone numbers use international normalization and are globally unique across customer accounts.
- A phone number is an unverified contact detail only; it is never used for authentication, account recovery, or notifications.
- Adding/replacing a phone saves the normalized number directly; initial change limit is once per 24 hours (configurable).
- Phone change cooldowns do not apply to password changes.

### Password and account security

- Passwords are securely hashed; plaintext passwords are never stored.
- Sensitive changes may require recent reauthentication.
- Password reset uses expiring, single-use verification information.
- Successful password or email changes revoke the customer's active long-lived device sessions.
- Failed login, email-verification, and password-reset requests are rate-limited as specified in `AGENTS.md` and this phase.

### Account deletion and deactivation

- Account deletion revokes all sessions, invalidates short-lived credentials, blocks future normal use, and clears the customer's cart.
- Pre-confirm reservations are released, subject to the payment-in-progress protection rule.
- Orders, payments, invoices, and required audit/financial records are retained.
- Personally identifying information is anonymized/pseudonymized in the retained Users row and historical snapshots only as required by retention policy; do not reassign historical orders to a shared system user.
- Payment activity must be reconciled before data needed for reconciliation or payment-protected inventory is discarded.

## 1.7 Sessions and multi-device behavior

- Each device/login has its own long-lived database-backed session and corresponding short-lived session.
- Initial configurable values: short-lived session approximately 30 minutes; long-lived database session approximately 30 days; optional absolute maximum approximately 90 days.
- Short-lived sessions are not sliding-renewed and are not proactively renewed at half-life.
- After short-session expiry, the client calls `/refresh`. A new short session is issued only if its matching long-lived DB session exists, is unexpired, and is not revoked.
- Each device can be revoked independently. Logout-all revokes every device session.
- Passive short-session expiry does not release checkout inventory reservations.
- Logout invalidates the current short session, revokes its long-lived session, and clears the customer's shared cart.
- Checkout-owner policy: explicit logout cancels only a pre-confirm Checkout in `RESERVATION_PENDING` or `ACTIVE` when the logging-out device owns it. Logout from a non-owner revokes only that device and clears the shared Cart without cancelling the Checkout. Logout-all cancels only pre-confirm Checkout. Once status is `CONFIRMING`, Confirm has been accepted and recovery completes it or records a definitive abort; logout does not cancel it. `CONFIRMED` Checkouts are never cancelled by logout.
- After Confirm/payment start, payment-protected stock must not be released until provider status is resolved/reconciled, regardless of session revocation.

## Use Cases and Workflows

## 3.1 Registration and verification

**Register:** validate required first name, last name, unique email, and password; create an email-unverified account; securely hash password; create expiring verification challenge; request verification email. Login remains blocked until verification succeeds.

**Verify email:** validate challenge purpose, destination, hash/code, expiry, attempt limit, and unused state; consume it once and mark email verified. Invalid, expired, or consumed challenge is rejected.

**Add/replace phone:** normalize the international number, enforce global uniqueness and the change cooldown, then save it as an unverified contact detail. It has no authentication, recovery, or notification role.

## 3.2 Authentication and account changes

**Login:** check account status, verified email, failed-login limits, and password; create one long-lived database session for the device plus its short-lived session. Email-unverified or deactivated accounts cannot authenticate.

**Refresh:** call `POST /refresh` only after short-session expiry. Validate the matching long-lived database session; issue a new short session only if that record is active, unexpired, and unrevoked. Otherwise require full login. Refresh/revocation races must not revive revoked sessions.

**Logout:** invalidate current short session, revoke current device long session, clear shared cart. If the device owns the pre-confirm checkout, cancel it and release reservation. A non-owner logout preserves the separate active checkout snapshot/reservation. Logout-all revokes all devices and cancels/releases shared pre-confirm checkout. Do not release payment-protected inventory until payment is reconciled.

**Password reset/change and email change:** challenges are single-use and expire. Email change applies the cooldown and requires reverification. Password changes have no 24-hour cooldown. Successful password/email changes revoke active device sessions.

## 3.3 Profile, address, and account deletion

Profile/address operations require authentication and ownership validation. Addresses are persisted server-side. Checkout verifies that the selected address belongs to the customer; completed orders retain an address snapshot.

**Account deletion:** verify/reauthenticate the request as required; revoke all sessions; clear cart; cancel/release pre-confirm checkout; reconcile in-flight provider payment before releasing protected inventory or removing reconciliation data; anonymize the retained Users row without changing its ID; retain order/payment/invoice/audit history and historical snapshots.

## Requirement Traceability

The IDs are acceptance-test traceability keys. Their required behavior is fully specified in this phase's business rules, workflows, and database constraints.

| Requirement ID | Required capability |
|---|---|
| `FR-AUTH-001` | Register Customer |
| `FR-AUTH-002` | Mandatory Email |
| `FR-AUTH-002A` | Required Name Fields |
| `FR-AUTH-002B` | Optional Phone at Registration |
| `FR-AUTH-003` | Unique Email |
| `FR-AUTH-004` | Secure Password Storage |
| `FR-AUTH-005` | Initial Email-Unverified State |
| `FR-AUTH-006` | Block Login Before Email Verification |
| `FR-AUTH-007` | Allow Use After Email Verification |
| `FR-AUTH-008` | Account Deactivation |
| `FR-EMAIL-001` | Generate Email Verification |
| `FR-EMAIL-002` | Send Email Verification |
| `FR-EMAIL-003` | Verify Email |
| `FR-EMAIL-004` | Reject Invalid Code |
| `FR-EMAIL-005` | Reject Expired Code |
| `FR-EMAIL-006` | Prevent Verification Reuse |
| `FR-EMAIL-007` | Resend Verification Email |
| `FR-EMAIL-008` | Limit Verification Attempts |
| `FR-PHONE-001` | Optional Phone |
| `FR-PHONE-002` | One Active Phone |
| `FR-PHONE-003` | Add Phone |
| `FR-PHONE-004` | International Phone Support |
| `FR-PHONE-005` | Normalize Phone |
| `FR-PHONE-006` | Global Phone Uniqueness |
| `FR-PHONE-010` | Remove Phone |
| `FR-PHONE-011` | Replace Phone |
| `FR-PHONE-012` | Limit Phone Change |
| `FR-AUTH-020` | Login |
| `FR-AUTH-021` | Invalid Credentials |
| `FR-AUTH-022` | Limit Login Attempts |
| `FR-AUTH-023` | Short-Lived Session |
| `FR-AUTH-024` | Long-Lived DB Session |
| `FR-AUTH-025` | Multiple Device Sessions |
| `FR-AUTH-026` | Refresh Endpoint |
| `FR-AUTH-027` | Refresh Requires Valid Long-Lived Session |
| `FR-AUTH-028` | No Proactive Short-Session Renewal |
| `FR-AUTH-029` | Session Revocation |
| `FR-AUTH-030` | Logout |
| `FR-AUTH-030A` | Revoke Current Long-Lived Session on Logout |
| `FR-AUTH-030B` | Invalidate Current Short-Lived Session on Logout |
| `FR-AUTH-030C` | Clear Cart on Logout |
| `FR-AUTH-031` | Logout All Devices |
| `FR-AUTH-032` | Session Expiration |
| `FR-PASS-001` | Change Password |
| `FR-PASS-002` | Password Reauthentication |
| `FR-PASS-003` | Forgot Password |
| `FR-PASS-004` | Reset Password |
| `FR-PASS-005` | Reset Expiration |
| `FR-PASS-006` | Reset One-Time Use |
| `FR-PASS-007` | Change Email |
| `FR-PASS-008` | Reverify Changed Email |
| `FR-PASS-009` | Email Change Cooldown |
| `FR-PASS-010` | No Password Cooldown |
| `FR-PASS-011` | Revoke Sessions After Password Change |
| `FR-PASS-012` | Revoke Sessions After Email Change |
| `FR-CUST-001` | View Profile |
| `FR-CUST-002` | Update Profile |
| `FR-CUST-003` | Protect Profile Ownership |
| `FR-ACCOUNT-DEL-001` | Customer Account Deletion |
| `FR-ACCOUNT-DEL-002` | Preserve Transaction Records |
| `FR-ACCOUNT-DEL-003` | Anonymize Deleted Customer |
| `FR-ACCOUNT-DEL-004` | Revoke Sessions on Deletion |
| `FR-ACCOUNT-DEL-005` | Clear Cart and Pre-Confirm Reservation |
| `FR-ADDR-001` | Add Address |
| `FR-ADDR-002` | View Addresses |
| `FR-ADDR-003` | Update Address |
| `FR-ADDR-004` | Delete Address |
| `FR-ADDR-005` | Address Ownership |
| `FR-ADDR-006` | Required Order Address |
| `FR-ADDR-006A` | Invoice Creation |
| `FR-ADDR-006B` | Email Invoice |
| `FR-ADDR-007` | Historical Address |

## Database Design

## 5.4 Accounts schema

Accounts and administrators share the same user identity. Authorization roles are stored separately. Seed `CUSTOMER` and `ADMIN` roles. A user may hold more than one role.

### `accounts.users`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK, UUIDv7 |
| `email` | varchar(320) | Required display/canonical address |
| `email_normalized` | varchar(320) | Required, lower-case/trimmed; unique |
| `password_hash` | varchar(500) | Required; password hash only |
| `first_name` | varchar(100) | Required |
| `last_name` | varchar(100) | Required |
| `email_verified_at` | timestamptz | Nullable until verified |
| `phone_e164` | varchar(16) | Nullable; normalized E.164 contact detail; globally unique when non-null |
| `account_status` | varchar(32) | `PENDING_EMAIL_VERIFICATION`, `ACTIVE`, `SUSPENDED`, `DELETED` |
| `last_email_changed_at` | timestamptz | Nullable; 24-hour change cooldown |
| `last_phone_changed_at` | timestamptz | Nullable; 24-hour replacement cooldown |
| `failed_login_count` | integer | Required, default 0, non-negative |
| `failed_login_window_started_at` | timestamptz | Nullable |
| `login_blocked_until` | timestamptz | Nullable; temporary account-level throttling |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |
| `deleted_at` | timestamptz | Nullable |

Constraints: unique `email_normalized`; unique partial index on non-null `phone_e164`; verified email required for `ACTIVE` status. `phone_e164` is optional, unverified profile contact data only. Login policy: five failed attempts per account per 15 minutes, enforced with concurrency-safe updates to these columns, plus ASP.NET Core IP/endpoint rate limiting. Verification send/guess limits use challenge state and ASP.NET Core IP/endpoint rate limiting.

Account deletion keeps the `users` row and its UUID to preserve historical references, sets `account_status = 'DELETED'`, replaces email/name/password with non-personal non-routable values, clears phone, revokes sessions/challenges, removes current addresses and roles as policy requires, and clears the cart. Historical order/invoice snapshots are retained and anonymized only where retention rules permit. Do not reassign orders to a shared system user.

### `accounts.roles`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `code` | varchar(40) | Required, unique (`CUSTOMER`, `ADMIN`) |
| `name` | varchar(80) | Required |

### `accounts.user_roles`

| Column | Type | Rules |
|---|---|---|
| `user_id` | uuid | FK → `users.id`, cascade on user hard-delete only |
| `role_id` | uuid | FK → `roles.id`, restrict |
| `created_at` | timestamptz | Required |

PK: (`user_id`, `role_id`).

### `accounts.user_sessions`

One row per device/login. The long-lived session secret is stored as a cryptographic hash; the short-lived credential is not stored here.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `user_id` | uuid | FK → `users.id` |
| `secret_hash` | varchar(200) | Required, unique |
| `device_name` | varchar(160) | Nullable |
| `user_agent` | varchar(500) | Nullable |
| `ip_address` | inet | Nullable; operational/security use only |
| `created_at` | timestamptz | Required |
| `last_used_at` | timestamptz | Nullable |
| `expires_at` | timestamptz | Required; default lifetime 30 days, fixed |
| `revoked_at` | timestamptz | Nullable |
| `revoke_reason` | varchar(40) | Nullable |

Indexes: (`user_id`, `revoked_at`, `expires_at`); unique `secret_hash`; add an FK index for `user_id`. `expires_at` is a fixed, non-sliding long-session expiry (initially 30 days). The short-lived access credential carries the `user_session_id`; every authenticated API request validates that this row exists, belongs to the credential's user, is not revoked, and has not expired. Credential transport/handler (cookie vs bearer) is an explicit open implementation decision; do not assume JWT or cookie authentication. This makes logout, logout-all, password/email changes, and account deletion invalidate already-issued short-lived credentials immediately; checking only at `/refresh` is insufficient. `/refresh` is allowed only after the short-lived credential expires and must lock/recheck the same row before issuing a new credential. Refresh and revocation serialize on the session row so a revoked session cannot be renewed. IP-based throttling is enforced by ASP.NET Core Rate Limiting middleware for a single API instance and by a trusted reverse proxy/API gateway or approved shared limiter when multiple instances run; it is not a business table.

### `accounts.verification_challenges`

Supports email verification, email change, and password reset only.

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `user_id` | uuid | FK → `users.id` |
| `purpose` | varchar(32) | `EMAIL_VERIFY`, `EMAIL_CHANGE`, `PASSWORD_RESET` |
| `destination_normalized` | varchar(320) | Required normalized email snapshot |
| `token_hash` | varchar(200) | Required; hash/HMAC only, never raw code/token |
| `status` | varchar(16) | `PENDING`, `CONSUMED`, `EXPIRED`, `REVOKED`, `LOCKED` |
| `attempt_count` | integer | Required, default 0 |
| `max_attempts` | integer | Required, default 5 |
| `expires_at` | timestamptz | Required |
| `consumed_at` | timestamptz | Nullable |
| `revoked_at` | timestamptz | Nullable |
| `created_at` | timestamptz | Required |

At most one `PENDING` challenge per (`user_id`, `purpose`) using a partial unique index; creating a replacement first revokes the previous challenge. `destination_normalized` stores the requested email. A successful challenge is single-use. For email change, retain the existing email until the new address verifies, set the account to `PENDING_EMAIL_VERIFICATION`, and revoke all sessions when the change is initiated; the account cannot log in until verification atomically replaces the email and reactivates it. The final `users.email_normalized` and non-null `users.phone_e164` unique indexes are authoritative. Phone numbers are unverified profile contact data and are never used as trusted identity or notification channels in V1. Keep challenge rows long enough to enforce send/guess limits and audit abuse; expired rows may be purged after the configured retention period.

### `accounts.user_addresses`

| Column | Type | Rules |
|---|---|---|
| `id` | uuid | PK |
| `user_id` | uuid | FK → `users.id` |
| `label` | varchar(50) | Nullable, e.g. Home/Office |
| `recipient_name` | varchar(160) | Required |
| `contact_phone_e164` | varchar(16) | Nullable |
| `address_line1` | varchar(200) | Required |
| `address_line2` | varchar(200) | Nullable |
| `city` | varchar(100) | Required |
| `region` | varchar(100) | Nullable |
| `postal_code` | varchar(30) | Nullable |
| `country_code` | char(2) | Required ISO 3166-1 alpha-2 |
| `is_default` | boolean | Required, default false |
| `created_at` | timestamptz | Required |
| `updated_at` | timestamptz | Required |

At most one default address per user using a partial unique index. Address ownership is validated by Accounts. Orders copy a full immutable address snapshot at order creation; later address edits/deletion do not change historical orders.

## Cross-Module Contracts and Failure Handling

- Registration/verification and password-reset notifications use the Notifications module contracts.
- Session/logout operations send the Cart clear command and the Checkout pre-Confirm cancellation command according to owner-device rules.
- Account deletion retains transaction history and does not release payment-protected inventory.
- Orders and historical snapshots retain the original UserId; no shared system user is substituted.

## Security and Authorization Tests
- Verify unverified, suspended, deleted, or otherwise inactive accounts cannot authenticate.
- Verify an authenticated request with a revoked/expired `user_session_id` is rejected immediately; verify refresh cannot race past revocation.
- Verify `CUSTOMER` cannot call `ADMIN` endpoints (403), anonymous callers cannot access protected endpoints (401), and users cannot access another user's profile/address/session resources.
- Verify role changes invalidate affected sessions or make stale role claims unusable.
- Verify five failed attempts for one account within 15 minutes trigger the configured temporary block, the block expires as specified, and successful login clears the failure window.
- Verify named IP/endpoint policies return 429 when their configured limits are exceeded; verify client-supplied forwarding headers cannot bypass IP partitioning.
- Verify verification challenges enforce expiry, single use, and attempt limits; rate limiting does not disclose whether an email exists.
- Verify no ASP.NET Core Identity tables or `IdentityDbContext` migrations are created.

