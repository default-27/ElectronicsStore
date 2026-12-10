---
name: external-provider-integration
description: Integrate external providers through module-owned ports with idempotency, secure configuration, bounded calls, and reconciliation of ambiguous outcomes.
---

# External Provider Integration

Use this skill whenever a module integrates with a payment, storage, or other external provider. Resend email has a dedicated skill.

## Boundaries
- Keep provider SDKs and HTTP details in the owning module's Infrastructure layer.
- Define narrow Application-owned ports and provider-neutral request/result models.
- Do not leak provider SDK types into Domain, Application contracts, other modules, or frontend code.
- Provider choice remains unselected for payments and production object storage. Do not add an SDK or credentials until approved.

## Reliability and transactions
- Never call a provider while holding a database transaction, row lock, or long-running unit of work.
- Persist a durable intent and idempotency key before an external operation where supported.
- Use a stable idempotency key per business operation; retries of the same operation must reuse it, not create a new intent.
- Treat timeouts, connection loss, incomplete responses, and process crashes after a request as UNKNOWN unless authoritative provider evidence proves success or failure.
- Reconcile UNKNOWN operations by querying the provider using stable provider references/idempotency keys. Do not blindly retry a non-idempotent operation.
- Validate provider identity, merchant/account, object/reference, amount, currency, and final status before accepting a result.
- Webhook handlers must authenticate signatures, validate payload identity, deduplicate provider event IDs, tolerate duplicate/out-of-order events, and persist the event before acknowledging when required by the provider contract.

## Security and operations
- Store credentials only in approved secret configuration. Never log keys, full payment credentials, signatures, or raw sensitive provider payloads.
- Apply bounded timeouts, cancellation, sanitized errors, and appropriate retry rules. Do not retry permanent validation/authentication failures.
- Provider calls require explicit approval in development/sandbox; live operations and production credentials are prohibited unless the user approves them.

## Testing
- Use provider fakes/contract test doubles for ordinary unit and integration tests.
- Test duplicate requests, timeouts before/after provider acceptance, malformed/invalid signatures, duplicate webhooks, out-of-order events, mismatched amount/currency/reference, and reconciliation.
- Never use live payment credentials or move real money during automated tests.
