---
name: verification
description: Verify a finished change before calling it done. Use after any code change (backend or frontend), before reporting completion, committing, or opening a PR - runs the quality gates, reads the diff, confirms no test was weakened to make it pass, and reports pass/fail with evidence.
---

# Verification

Done is the gates being run and observed, with the results stated explicitly. Green tests are not enough on their own: a test can be quietly loosened so it passes no matter what, so always read the diff.

## Procedure

1. **Scope the change.** From the repository root:
   ```bash
   git status --short
   git diff --stat HEAD
   ```
   Include untracked files (`git status` lists them). Note which areas changed: `src/backend`, `tests`, `src/frontend`.

2. **Audit the diff for weakened tests.**
   ```bash
   bash .claude/skills/verification/scripts/test-diff-audit.sh        # vs HEAD (working tree + staged)
   bash .claude/skills/verification/scripts/test-diff-audit.sh main   # or vs a base ref
   ```
   Then read every changed test file's diff yourself (`git diff HEAD -- <file>`). For each flagged item decide: justified by the requested behavior change, or weakening. Red flags and how to judge them: [reference.md](reference.md).

3. **Run the gates** for the touched areas (all by default):
   ```bash
   bash .claude/skills/verification/scripts/check.sh            # backend + frontend
   bash .claude/skills/verification/scripts/check.sh backend    # dotnet build + test
   bash .claude/skills/verification/scripts/check.sh frontend   # npm lint + test + build
   ```
   Read the output; do not infer results from exit codes alone. Record counts (passed/failed/skipped) and the 0-warning build line.

4. **Fix, never loosen.** If a gate fails, fix the production code. Change a test only when the requested behavior changed, and say so explicitly in the report. Never delete, skip, or relax a test, assertion, lint rule, or warning level to get green.

5. **Report** using the template in [reference.md](reference.md#report-template): each gate with its observed result, the test-diff audit outcome, anything not run and why. Never say "should pass" — say what ran and what you saw.

## Rules
- Do not run gates against persistent databases; integration tests create disposable `online_shop_test_<guid>` databases themselves.
- Do not print secrets while verifying (no `dotnet user-secrets list`, no connection strings in output).
- If a gate cannot run (e.g. PostgreSQL unreachable), report it as **not verified**, not as passed.
