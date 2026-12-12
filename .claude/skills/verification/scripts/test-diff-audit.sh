#!/usr/bin/env bash
# Flags signs of weakened tests or gates in the diff. Usage: test-diff-audit.sh [base-ref]  (default HEAD)
# Compares the working tree (staged + unstaged) with base-ref, and lists untracked test files.
# Findings are prompts for review, not verdicts: read each flagged diff and judge it.
set -uo pipefail
export GIT_CONFIG_COUNT=1 GIT_CONFIG_KEY_0=core.safecrlf GIT_CONFIG_VALUE_0=false

base="${1:-HEAD}"
root="$(git rev-parse --show-toplevel)" || exit 2
cd "$root" || exit 2

test_paths=('tests/' 'src/frontend/src/*.test.js' 'src/frontend/src/*.test.jsx' 'src/frontend/src/test/')
gate_paths=('Directory.Build.props' 'Directory.Packages.props' 'global.json' '*.csproj' '*.slnx' '.editorconfig' 'src/frontend/package.json' 'src/frontend/vite.config.js' 'src/frontend/.oxlintrc.json')

findings=0
flag() { echo "  ! $1"; findings=$((findings + 1)); }

echo "Base: $base"
echo
echo "== Changed test files =="
changed_tests=$(git diff --name-status "$base" -- "${test_paths[@]}")
untracked_tests=$(git ls-files --others --exclude-standard -- "${test_paths[@]}")
if [[ -z "$changed_tests$untracked_tests" ]]; then
  echo "  (none)"
else
  [[ -n "$changed_tests" ]] && echo "$changed_tests" | sed 's/^/  /'
  [[ -n "$untracked_tests" ]] && echo "$untracked_tests" | sed 's/^/  ?? /'
fi

deleted=$(git diff --name-only --diff-filter=D "$base" -- "${test_paths[@]}")
[[ -n "$deleted" ]] && while read -r f; do flag "deleted test file: $f"; done <<< "$deleted"

echo
echo "== Removed vs added test cases and assertions (tracked test files) =="
diff_text=$(git diff -U0 "$base" -- "${test_paths[@]}")
# Count occurrences (not lines) on removed or added diff lines (excluding the ---/+++ file headers).
removed_lines=$(grep -E '^-' <<< "$diff_text" | grep -vE '^--- ' || true)
added_lines=$(grep -E '^[+]' <<< "$diff_text" | grep -vE '^[+][+][+] ' || true)
count() { grep -oE "$2" <<< "$1" | wc -l | tr -d ' '; }
case_re='\[(Fact|Theory)|(^|[^A-Za-z0-9_.])(it|test)(\.(only|skip|todo)|\.each\([^)]*\))?\('
assert_re='Assert\.[A-Za-z]+\(|expect\(|\.Should\(\)'
removed_cases=$(count "$removed_lines" "$case_re")
added_cases=$(count "$added_lines" "$case_re")
removed_asserts=$(count "$removed_lines" "$assert_re")
added_asserts=$(count "$added_lines" "$assert_re")
echo "  test cases:  -$removed_cases / +$added_cases"
echo "  assertions:  -$removed_asserts / +$added_asserts"
(( removed_cases > added_cases )) && flag "more test cases removed than added"
(( removed_asserts > added_asserts )) && flag "more assertions removed than added"

echo
echo "== Skips, focus, loosened assertions, swallowed errors (added lines) =="
added=$(grep -E '^\+[^+]' <<< "$diff_text" || true)
untracked_content=""
if [[ -n "$untracked_tests" ]]; then
  untracked_content=$(while read -r f; do [[ -f "$f" ]] && sed "s|^|+$f: |" "$f"; done <<< "$untracked_tests")
fi
scan() {
  local label="$1" pattern="$2" hits
  hits=$(printf '%s\n%s\n' "$added" "$untracked_content" | grep -E "$pattern" || true)
  if [[ -n "$hits" ]]; then
    flag "$label"
    echo "$hits" | head -10 | sed 's/^/      /'
  fi
}
scan "skipped test" 'Skip\s*=|\b(it|test|describe)\.skip\(|\bx(it|describe|test)\(|\.todo\('
scan "focused test (.only skips the rest)" '\b(it|test|describe)\.only\('
scan "loose assertion" 'toBeTruthy\(\)|toBeDefined\(\)|toBeGreaterThan\(0\)|Assert\.NotNull\(|Assert\.True\([^)]*!= *null|toThrow\(\)'
scan "swallowed error in test" 'catch *(\([^)]*\))? *\{ *\}|\.catch\(\(\) *=> *(\{ *\}|undefined|null)\)'
scan "sleep/timeout increase" 'Task\.Delay\(|Thread\.Sleep\(|setTimeout\(|timeout: *[0-9]{4,}'

echo
echo "== Gate configuration changes =="
gate_diff=$(git diff -U0 "$base" -- "${gate_paths[@]}")
if [[ -z "$gate_diff" ]]; then
  echo "  (none)"
else
  git diff --stat "$base" -- "${gate_paths[@]}" | sed 's/^/  /'
  hits=$(grep -E '^\+[^+]' <<< "$gate_diff" | grep -iE 'NoWarn|TreatWarningsAsErrors *>? *false|WarningLevel|generated_code|severity *= *(none|silent|suggestion)|"off"|"allow"' || true)
  [[ -n "$hits" ]] && { flag "warnings/lint relaxed in build or lint configuration"; echo "$hits" | sed 's/^/      /'; }
  removed_projects=$(grep -E '^-[^-].*<Project Path=.*[Tt]ests' <<< "$gate_diff" || true)
  [[ -n "$removed_projects" ]] && { flag "test project removed from solution"; echo "$removed_projects" | sed 's/^/      /'; }
fi

echo
echo "== Inline suppressions added anywhere =="
supp=$(git diff -U0 "$base" | grep -E '^\+[^+]' | grep -E '#pragma warning disable|SuppressMessage|(es|ox)lint-disable|@ts-ignore' || true)
if [[ -n "$supp" ]]; then flag "new inline suppressions"; echo "$supp" | head -10 | sed 's/^/      /'; else echo "  (none)"; fi

echo
if (( findings == 0 )); then
  echo "Audit: no red flags found. Still read the changed test diffs before reporting."
else
  echo "Audit: $findings item(s) to review. Justify each against the requested change or fix it."
fi
exit 0
