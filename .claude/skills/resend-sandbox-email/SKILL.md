---
name: resend-sandbox-email
description: Implement email delivery through the Resend .NET SDK in Notifications.Infrastructure, using the configured Resend sandbox safely.
---

# Resend Sandbox Email

Use this skill for Notifications email implementation and email-provider tests.

## Approved setup
- Use the official Resend .NET SDK in `Notifications.Infrastructure`, behind the Notifications module's email-provider abstraction.
- Read settings from typed, validated configuration: `Resend:ApiKey`, `Resend:From`, `Resend:Sandbox:Enabled`, and `Resend:Sandbox:Recipient`.
- The committed `appsettings.example.json` contains placeholders only. Real API keys belong in .NET User Secrets or ignored local development configuration.
- Development sender: `Online Shop <onboarding@resend.dev>`.
- Development sandbox recipient: `delivered@resend.dev`.
- When sandbox mode is enabled, every test send must be routed to the configured sandbox recipient, regardless of the requested customer address. Never send sandbox mail to a real customer.
- Real customer delivery requires an approved verified sending domain and explicit configuration change. Do not enable it as part of ordinary V1 sandbox work.

## Implementation rules
- Keep Resend request/response types inside Notifications.Infrastructure.
- Use stable notification/delivery identifiers for idempotency and duplicate suppression; do not assume a provider retry is automatically safe.
- Apply timeouts, cancellation, sanitized provider errors, and bounded retry behavior for transient failures.
- Never log the API key, verification token/code, password-reset token, or full sensitive recipient content.
- Do not send email during a database transaction. Persist notification intent and process it through the approved durable messaging flow.

## Testing
- Use a fake email provider for normal unit, integration, and verification-flow tests.
- Test sandbox routing: a requested recipient is replaced by the configured sandbox recipient whenever sandbox mode is enabled.
- Test missing/invalid configuration, provider rejection, timeout, duplicate delivery request, transient failure, and retry behavior.
- A real sandbox API send is an external side effect and requires user approval. Never run live customer-delivery tests without explicit approval.
