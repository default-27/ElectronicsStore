---
name: security-configuration
description: Configure ASP.NET Core secrets, appsettings, User Secrets, authentication/session protections, authorization, rate limits, PII handling, and secure operational logging.
---

# Security and Configuration

Use this skill for project configuration, accounts, protected APIs, provider credentials, or any feature handling personal/payment data.

## Configuration and secrets

- `appsettings.example.json` is a committed template with placeholders. ASP.NET Core does not load this filename automatically.
- Keep `appsettings.json` for non-secret defaults. Use .NET User Secrets for local development secrets (preferred) or an ignored `appsettings.Development.json`. Configure `UserSecretsId` on the API project and ensure local secret files are in `.gitignore`.
- Bind configuration through typed options and validate required values at startup or at the owning integration boundary.
- Never commit or log API keys, passwords, connection-string passwords, signing keys, session secrets, verification tokens/codes, payment secrets, or webhook secrets.
- Production secrets come from deployment secret providers/environment configuration, not the committed example file.

## ASP.NET Core built-in security pipeline

- Use framework middleware: `AddAuthentication`/`UseAuthentication`, `AddAuthorization`/`UseAuthorization`, and `AddRateLimiter`/`UseRateLimiter`.
- The application uses custom Accounts persistence and session management. Do not use ASP.NET Core Identity, `IdentityDbContext`, `UserManager`, `SignInManager`, Identity UI, or Identity-generated tables.
- Accounts creates the `ClaimsPrincipal` from persisted user/session/role data. Include a stable user identifier and `user_session_id`; use `CUSTOMER`/`ADMIN` role claims for role/policy authorization.
- Validate the current Accounts user and session for each authenticated request. Resource ownership is checked by the owning Application use case, not trusted from a client-supplied ID or role claim alone.
- Credential handler/transport (cookie vs bearer) is not selected. Do not introduce JWT, cookie, or another authentication scheme until explicitly approved; keep the Accounts session contract unchanged.
- Use named endpoint/IP rate-limit policies for login, email verification send/guess, and password reset. Middleware request limits complement, but do not replace, Accounts' persisted five-failed-login-per-account/15-minute rule and verification challenge attempt counts.
- ASP.NET Core's built-in rate limiter is process-local. For multiple application instances, require trusted reverse-proxy/API-gateway or approved distributed IP limiting. Configure forwarded headers only for known proxies.

## API and identity controls

- Enforce authentication, role authorization, and resource ownership on the server. A client-supplied UserId is not proof of ownership.
- Rate-limit login, verification send/guess, password reset, and other abuse-prone operations according to the phase; use account and IP dimensions where specified. Do not permanently lock an account solely because an attacker controls an identifier.
- Passwords are securely hashed; raw passwords and challenge values are never stored. Store only a cryptographic hash/HMAC of verification/reset tokens and use single-use, expiring challenge state.
- Session revocation must invalidate active credentials as specified by the Accounts phase. Refresh and revocation must serialize so a revoked session cannot be renewed.
- Phone is unverified optional profile contact data only in V1. Never use it for authentication, account recovery, or notifications.
- For cookie-based authentication, use Secure, HttpOnly, appropriate SameSite, and CSRF protection. Follow the actual approved session transport; do not invent a new auth mechanism.

## Data and logs

- Collect only necessary personal data. Protect stored sensitive recipient details and use anonymization/deletion rules in the owning module.
- Never log secrets, raw session tokens, password material, verification codes, full payment credentials, or unnecessary PII. Sanitize provider errors and inbound callback payloads.
- Use HTTPS in production, secure CORS configuration, structured logs, and security/operational audit records required by the phase.
- Return generic authentication failures where appropriate and structured non-sensitive API errors.
