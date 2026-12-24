#!/usr/bin/env bash
# Generates a solution with --aspire and starts its AppHost for real, then checks that:
#   1. the service becomes healthy, so it reaches the database and the queue
#   2. an order is confirmed by its events
#   3. the dashboard shows the request and both events in one trace
# It then stops the AppHost and removes the containers and data volumes it created.
#
# Usage: smoke-aspire.sh <case-name> [dotnet new options...]
#   e.g. smoke-aspire.sh postgresql --database PostgreSql
# Requires Linux, Docker, jq, the installed template, the Aspire CLI (dotnet tool install --global Aspire.Cli) and
# dotnet-ef (dotnet tool install --global dotnet-ef).
# ASPIRE_CLI overrides the command used to run the CLI.
set -euo pipefail

CASE="$1"; shift
WORK="${VERIFY_WORK_DIR:-${TMPDIR:-/tmp}/eda-aspire}/$CASE"
NAME="Acme.Smoke"
ASPIRE="${ASPIRE_CLI:-aspire}"
export NO_COLOR=1

fail() { echo "FAIL [$CASE]: $*" >&2; exit 1; }

rm -rf "$WORK" && mkdir -p "$WORK"
dotnet new eda -n "$NAME" -o "$WORK" --aspire "$@" >/dev/null
cd "$WORK"

cli() { local command="$1"; shift; "$ASPIRE" $command "$@" --apphost "$NAME.AppHost/$NAME.AppHost.csproj" --nologo --non-interactive; }
# Cleaning up fails while a container is still shutting down (SQL Server takes a while), so retry.
cleanup() {
  for _ in $(seq 1 12); do
    if cli stop --force --volumes >/dev/null 2>&1; then
      # The CLI can miss the volume of a container that was still stopping. A volume in use is not removed.
      docker volume ls --quiet --filter "name=^${NAME,,}.apphost-" | xargs -r docker volume rm >/dev/null 2>&1 || true
      return
    fi
    sleep 5
  done
  echo "warning: could not remove every container and volume of $CASE" >&2
}
trap cleanup EXIT

# The http profile needs no trusted development certificate.
cli start --launch-profile http >start.log 2>&1 || { tail -40 start.log; fail "the AppHost did not start"; }

cli "wait api" --timeout 300 >wait.log 2>&1 || { tail -5 wait.log; cli "logs api" 2>/dev/null | tail -40; fail "the service did not become healthy"; }

# The database starts without tables. Aspire generates its password, so take the connection string from the service.
pid=$(pgrep -f "^$PWD/$NAME.Api/bin/.*/$NAME.Api" | head -1)
ConnectionStrings__Database=$(tr '\0' '\n' <"/proc/$pid/environ" | sed -n 's/^ConnectionStrings__Database=//p')
[ -n "$ConnectionStrings__Database" ] || fail "the service has no database connection string"
export ConnectionStrings__Database
# Build the migration in a copy, because the service is using the files here.
MIGRATIONS=$(mktemp -d)
cp -r . "$MIGRATIONS"
(cd "$MIGRATIONS"
 dotnet ef migrations add Initial -p "$NAME.Infrastructure" -s "$NAME.Api" -o Persistence/Migrations
 dotnet ef database update -p "$NAME.Infrastructure" -s "$NAME.Api") >ef.log 2>&1 || { tail -20 ef.log; fail "could not create the tables"; }
rm -rf "$MIGRATIONS"

url=$(tr '\0' '\n' <"/proc/$pid/environ" | sed -n 's/^ASPNETCORE_URLS=//p' | tr ';' '\n' | grep '^http://' | head -1)
order=$(curl -fsS "$url/orders" -H 'content-type: application/json' -d '{"sku":"SKU-1","quantity":1}' | jq -r .id)
status=""
for _ in $(seq 1 30); do
  status=$(curl -fsS "$url/orders/$order" | jq -r .status)
  [ "$status" = Confirmed ] && break
  sleep 1
done
[ "$status" = Confirmed ] || { cli "logs api" 2>/dev/null | tail -40; fail "the order is $status"; }

# One trace holds the request and both events.
names=""
for _ in $(seq 1 15); do
  names=$(cli "otel spans api" --format Json 2>/dev/null \
    | jq -r '(map(select(.name == "POST /orders")) | last.traceId) as $t | map(select(.traceId == $t).name) | unique | join(" ")' || true)
  [[ "$names" == *inventory.stock-reserved.v1*orders.order-placed.v1* ]] && break
  sleep 2
done
[[ "$names" == *inventory.stock-reserved.v1*orders.order-placed.v1* ]] || fail "the trace of the request does not hold both events: $names"

echo "PASS [$CASE]: healthy, an order was confirmed, and its trace holds both events"
