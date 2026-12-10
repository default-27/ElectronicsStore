# Frontend (React + Vite, JavaScript)

Application shell only (Phase 00). See `.claude/CLAUDE.md` for project setup.

| Script | Purpose |
|---|---|
| `npm run dev` | Dev server on http://localhost:5173; proxies `/api` and `/health` to the API (`API_PROXY_TARGET`, default `http://localhost:5080`). |
| `npm run build` | Production build into `dist/`. |
| `npm run lint` | oxlint. |
| `npm test` | Vitest (jsdom + Testing Library), single run. |
