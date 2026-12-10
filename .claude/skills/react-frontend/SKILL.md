---
name: react-frontend
description: Implement ReactJS JavaScript features with accessible UI, reliable API integration, loading/error states, and focused frontend tests.
---

# ReactJS Frontend

Use this skill for frontend features and UI/API integration.

## Structure and boundaries
- Use ReactJS with JavaScript, not TypeScript. Follow the project structure established in Phase 00.
- Keep components focused. Separate route/page composition, reusable UI, feature state, API access, and presentation where the feature complexity justifies it.
- Do not introduce a router, state manager, UI framework, form library, styling framework, data-fetching library, or test runner unless selected or approved.
- Keep backend business rules authoritative. The frontend may provide feedback but must not enforce security, stock, price, discount, role, ownership, payment, or order invariants.

## API integration
- Use the established API client/service boundary and the backend's actual request/response contracts.
- Handle loading, success, empty, validation, unauthorized, forbidden, conflict, rate-limit, network, and unexpected-error states.
- Do not trust client-supplied user IDs or role data. Do not treat redirects, timers, cached prices, or client state as proof of payment or stock status.
- Prevent accidental duplicate submissions for operations that create or advance checkout, orders, payments, or reservations; rely on server idempotency as the final safeguard.
- Follow the approved authentication transport and credential behavior. Do not assume cookies, JWT, or localStorage token storage.

## UI quality
- Use semantic HTML, keyboard-accessible controls, visible focus, labels, form error association, and appropriate accessible names.
- Provide responsive layouts and useful loading/empty/error feedback.
- Avoid exposing secrets or sensitive personal/payment information in browser code, URL parameters, logs, analytics, or public environment variables.

## Testing
- Test component behavior, form validation, API success/error states, authorization-dependent rendering, rate-limit responses, and duplicate-submit prevention.
- Use the test runner already selected by the project. Do not add one without approval.
- Run the frontend's existing lint, test, and build scripts. Do not claim a backend rule is tested by frontend tests.
