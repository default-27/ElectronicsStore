#!/usr/bin/env bash
# Runs the project's quality gates and prints a summary. Usage: check.sh [all|backend|frontend]
# Read the full output as well; the summary is a convenience, not the evidence.
set -uo pipefail

scope="${1:-all}"
root="$(git rev-parse --show-toplevel 2>/dev/null || pwd)"
cd "$root" || exit 2

declare -a results=()
status=0

run_gate() {
  local name="$1"; shift
  echo
  echo "=== $name: $* ==="
  if "$@"; then
    results+=("PASS  $name")
  else
    results+=("FAIL  $name")
    status=1
  fi
}

if [[ "$scope" == "all" || "$scope" == "backend" ]]; then
  # Capture the whole output first (never pipe into grep -q: an early exit can leave the build running
  # in the background and race the test build over obj/ files).
  run_gate "backend build" bash -c 'out=$(dotnet build src/backend/OnlineShop.slnx 2>&1); code=$?; echo "$out"; [[ $code -eq 0 ]] && grep -qE "^\s*0 Warning\(s\)" <<< "$out"'
  run_gate "backend tests" dotnet test --solution src/backend/OnlineShop.slnx
fi

if [[ "$scope" == "all" || "$scope" == "frontend" ]]; then
  # oxlint exits 0 on warnings; treat any warning as a failure.
  run_gate "frontend lint" bash -c 'cd src/frontend && out=$(npm run lint 2>&1); echo "$out"; ! echo "$out" | grep -qiE "warning|error\("'
  run_gate "frontend tests" bash -c 'cd src/frontend && npm test'
  run_gate "frontend build" bash -c 'cd src/frontend && npm run build'
fi

echo
echo "=== Gate summary ($scope) ==="
printf '%s\n' "${results[@]}"
exit "$status"
