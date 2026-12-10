# Coding-Agent Permission Policies

These policies define the allowed working boundary for frontend and backend implementation.

## Which policy to load

- Frontend-only phase/task: load `FRONTEND_PERMISSION_POLICY.md`.
- Backend-only phase/task: load `BACKEND_PERMISSION_POLICY.md`.
- Full-stack or cross-layer task: load both files.
- If a task changes root-level project configuration, shared contracts, CI, deployment, or documentation outside the selected layer, ask before editing unless the selected phase explicitly authorizes it.

## Path mapping

The project roots created by Phase 00 are:

- `src/frontend`: ReactJS application directory.
- `src/backend`: ASP.NET Core solution/API directory.

Keep the paths in both permission policies synchronized with these roots if the repository layout is explicitly changed. Never guess a path or treat a similarly named directory as the project root.

## Important enforcement note

These Markdown files are agent instructions, not operating-system sandbox rules. They guide the agent's decisions but cannot technically block a tool call. To enforce the same boundaries, translate them into the native permissions format of the chosen coding agent (for example, Claude Code, OpenCode, or Codex). Do not invent or install multiple competing permission systems. The native configuration must preserve the same allow/ask/deny boundaries.

`allow` means the agent may perform the operation within the named scope. `ask` means stop and obtain explicit user approval before acting. `deny` means do not perform the operation, even if it would be convenient.
