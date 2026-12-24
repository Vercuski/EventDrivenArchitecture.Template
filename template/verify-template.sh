#!/usr/bin/env bash
# Generates a solution from the installed template and checks that:
#   1. no template directives are left in it
#   2. neither the template's own name nor its author's is left in it
#   3. its JSON files parse, Docker Compose accepts its compose files, and actionlint its pipeline (--ci github);
#      its agent files (--agents) name only what exists
#   4. it builds without warnings
#   5. its tests pass (needs Docker; SKIP_DOCKER_TESTS=1 runs only the fast ones)
#
# Usage: verify-template.sh <case-name> [dotnet new options...]
#   e.g. verify-template.sh postgresql --database PostgreSql
# Install the template first: dotnet new install <repository>/source (or the packed .nupkg)
set -euo pipefail

TEMPLATE_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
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
# (--ci, --agents and --shared-packages use the factory's workflows, MCP server and packages.)
if grep -rniE 'event[-_ ]?driven[-_ ]?architecture|vercuski' . | sed -E 's#Vercuski(/SoftwareFactory|\.Factory\.Mcp|\.BuildingBlocks\.)##g' | grep -iE 'event[-_ ]?driven[-_ ]?architecture|vercuski' ; then
  fail "the template's name or author is left in the output"
fi

# 3. configuration files. appsettings*.json may contain // comments on their own line.
while read -r file; do
  sed -E 's#^[[:space:]]*//.*##' "$file" | sed '1s/^\xEF\xBB\xBF//' | jq empty || fail "$file is not valid JSON"
done < <(find . -name '*.json')
DB_PASSWORD=Verify-only-1 docker compose --file compose.yaml config --quiet || fail "Docker Compose rejected compose.yaml"

# --ci github: a valid pipeline that pins one release of the factory, and a valid deployment
summary=""
if [ -f .github/workflows/pipeline.yml ]; then
  pipeline=.github/workflows/pipeline.yml
  "${ACTIONLINT:-actionlint}" "$pipeline" || fail "actionlint found problems in $pipeline"
  refs=$(sed -nE 's/^[[:space:]]*uses:[[:space:]]*//p' "$pipeline")
  ! grep -vE '^Vercuski/SoftwareFactory/\.github/workflows/(dotnet-ci|container|deploy-compose)\.yml@' <<<"$refs" \
    || fail "the pipeline calls something other than the factory's workflows"
  [ "$(sed 's/.*@//' <<<"$refs" | sort -u | wc -l)" = 1 ] || fail "the pipeline pins more than one factory release"
  project=$(sed -nE 's/^[[:space:]]*project:[[:space:]]*//p' "$pipeline")
  [ -f "$project" ] || fail "the pipeline builds $project, which was not generated"
  if [[ " $* " == *" --codeql false "* ]]; then codeql=off; else codeql=on; fi
  if grep -qE '^[[:space:]]+codeql: false' "$pipeline"; then found=off; else found=on; fi
  [ "$codeql" = "$found" ] || fail "CodeQL is $found in the pipeline, but should be $codeql"
  API_IMAGE=example/api:1 DB_PASSWORD=Verify1only QUEUE_CONNECTION=Endpoint=sb://example \
    docker compose --file deploy/docker-compose.yml config --quiet || fail "Docker Compose rejected deploy/docker-compose.yml"
  summary="; pipeline pins $(head -1 <<<"$refs" | sed 's/.*@//'), CodeQL $codeql"
elif [ -e deploy ] || [ -e .github ]; then
  fail "pipeline files were generated without --ci github"
fi

# --shared-packages: exactly the solutions generated with it use the packages
if [[ " $* " == *" --shared-packages "* ]]; then
  grep -q 'Vercuski.BuildingBlocks.' Directory.Packages.props || fail "the shared packages are not used"
  [ ! -e "$NAME.Infrastructure/Correlation" ] || fail "code that the shared packages replace was generated"
elif grep -rqE 'BuildingBlocks\.(AspNetCore|Domain)' .; then
  fail "the shared packages are used without --shared-packages"
fi

# --source-generators: exactly the solutions generated with it use the generators and analyzers
if [[ " $* " == *" --source-generators "* ]]; then
  grep -q 'vbb_layers' .editorconfig || fail "the analyzers have no rules in .editorconfig"
  [ "$(grep -l 'BuildingBlocks.Analyzers' ./*/*.csproj | wc -l)" = 3 ] || fail "the analyzers do not check three projects"
elif grep -rqE 'BuildingBlocks\.(Analyzers|Generators)|vbb_' .; then
  fail "the generators or analyzers are used without --source-generators"
fi

# --agents: the files name only files, types and skills that exist
if [ -f AGENTS.md ]; then
  agents=$(python3 "$TEMPLATE_DIR/check-agent-files.py" "$NAME") || fail "the agent files are wrong"
  summary="$summary; $agents"
elif [ -e CLAUDE.md ] || [ -e .claude ] || [ -e .mcp.json ]; then
  fail "agent files were generated without AGENTS.md"
fi

# 4. build
build_log=$(dotnet build "$NAME.slnx" -c Release 2>&1) || { grep -E 'error|warning' <<<"$build_log" | sort -u | head -20; fail "the build failed"; }
grep -qE '^\s*0 Warning\(s\)' <<<"$build_log" || { grep warning <<<"$build_log" | sort -u | head -20; fail "the build has warnings"; }

# 5. tests
filter=(); [ -z "${SKIP_DOCKER_TESTS:-}" ] || filter=(--filter 'TestCategory!=Docker')
test_log=$(dotnet test "$NAME.slnx" -c Release --no-build "${filter[@]}" 2>&1) || { grep -E '^ *Failed|Error Message|error' -A3 <<<"$test_log" | head -60; fail "tests failed"; }
echo "PASS [$CASE]: $(grep -oE 'Passed: +[0-9]+' <<<"$test_log" | tr -s ' ')$summary"
