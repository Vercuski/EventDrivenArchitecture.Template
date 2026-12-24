#!/usr/bin/env bash
# Generates a solution from the installed template and checks that:
#   1. no template directives are left in it
#   2. neither the template's own name nor its author's is left in it
#   3. its JSON files parse, and Docker Compose accepts compose.yaml
#   4. it builds without warnings
#   5. its tests pass (needs Docker; SKIP_DOCKER_TESTS=1 runs only the fast ones)
#
# Usage: verify-template.sh <case-name> [dotnet new options...]
#   e.g. verify-template.sh postgresql --database PostgreSql
# Install the template first: dotnet new install <repository>/source (or the packed .nupkg)
set -euo pipefail

CASE="$1"; shift
WORK="${VERIFY_WORK_DIR:-${TMPDIR:-/tmp}/eda-verify}/$CASE"
NAME="${VERIFY_NAME:-Acme.Verify}"

fail() { echo "FAIL [$CASE]: $*" >&2; exit 1; }

rm -rf "$WORK" && mkdir -p "$WORK"
dotnet new eda -n "$NAME" -o "$WORK" "$@" >/dev/null
cd "$WORK"
[ -f "$NAME.slnx" ] || fail "$NAME.slnx was not generated"

# 1. template directives
if grep -rnE '^[[:space:]]*(//)?#(if|else|elseif|elif|endif)\b|<!--#(if|else|elseif|endif)|^[[:space:]]*(//|#)~' . ; then
  fail "template directives left in the output"
fi

# 2. names
if grep -rniE 'event[-_ ]?driven[-_ ]?architecture|vercuski' . ; then
  fail "the template's name or author is left in the output"
fi

# 3. configuration files. appsettings*.json may contain // comments on their own line.
while read -r file; do
  sed -E 's#^[[:space:]]*//.*##' "$file" | sed '1s/^\xEF\xBB\xBF//' | jq empty || fail "$file is not valid JSON"
done < <(find . -name '*.json')
DB_PASSWORD=Verify-only-1 docker compose --file compose.yaml config --quiet || fail "Docker Compose rejected compose.yaml"

# 4. build
build_log=$(dotnet build "$NAME.slnx" -c Release 2>&1) || { grep -E 'error|warning' <<<"$build_log" | sort -u | head -20; fail "the build failed"; }
grep -qE '^\s*0 Warning\(s\)' <<<"$build_log" || { grep warning <<<"$build_log" | sort -u | head -20; fail "the build has warnings"; }

# 5. tests
filter=(); [ -z "${SKIP_DOCKER_TESTS:-}" ] || filter=(--filter 'TestCategory!=Docker')
test_log=$(dotnet test "$NAME.slnx" -c Release --no-build "${filter[@]}" 2>&1) || { grep -E '^ *Failed|Error Message|error' -A3 <<<"$test_log" | head -60; fail "tests failed"; }
echo "PASS [$CASE]: $(grep -oE 'Passed: +[0-9]+' <<<"$test_log" | tr -s ' ')"
