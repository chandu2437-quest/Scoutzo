#!/usr/bin/env bash
# Loads the starter movie catalog into the Azure database, using this machine:
#   1. opens the SQL firewall to your current IP (only for this run),
#   2. runs the API locally against Azure SQL (connection string read from Key Vault, never printed),
#   3. runs scripts/import-starter-catalog.sh against it (TMDB token from your user-secrets),
#   4. stops the local API and closes the firewall rule again.
set -euo pipefail

RG="${RG:-quest-rg}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
PORT=5099

VAULT="$(az keyvault list -g "$RG" --query "[?starts_with(name, 'quest-kv-')].name | [0]" -o tsv)"
SERVER="$(az sql server list -g "$RG" --query '[0].name' -o tsv)"
MY_IP="$(curl -s https://api.ipify.org)"

cleanup() {
  [[ -n "${API_PID:-}" ]] && kill "$API_PID" 2>/dev/null || true
  # `dotnet run` starts the API as a child process: stop whatever still listens on the port.
  lsof -ti "tcp:$PORT" | xargs kill 2>/dev/null || true
  az sql server firewall-rule delete -g "$RG" -s "$SERVER" -n seed-from-laptop --output none 2>/dev/null || true
}
trap cleanup EXIT

echo "==> Allowing $MY_IP to reach $SERVER for this run"
az sql server firewall-rule create -g "$RG" -s "$SERVER" -n seed-from-laptop --start-ip-address "$MY_IP" --end-ip-address "$MY_IP" --output none

echo "==> Starting the API locally against Azure SQL (applies migrations)"
export ConnectionStrings__BingeRadar="$(az keyvault secret show --vault-name "$VAULT" --name sql-connection-string --query value -o tsv)"
export Database__MigrateOnStartup=true
export ADMIN_KEY="$(openssl rand -hex 16)"
export Admin__ApiKey="$ADMIN_KEY"
export ASPNETCORE_URLS="http://localhost:$PORT"
# Development, so the TMDB token comes from this machine's user-secrets; the variables above still win over them.
export ASPNETCORE_ENVIRONMENT=Development
(cd "$ROOT" && dotnet run --project src/Host/BingeRadar.Api --no-launch-profile >/tmp/quest-seed-api.log 2>&1) &
API_PID=$!
for _ in $(seq 1 120); do curl -s -o /dev/null "http://localhost:$PORT/health" && break; sleep 2; done

echo "==> Importing the starter catalog from TMDB"
BINGERADAR_API_URL="http://localhost:$PORT" BINGERADAR_ADMIN_KEY="$ADMIN_KEY" "$ROOT/scripts/import-starter-catalog.sh"
echo "==> Done"
