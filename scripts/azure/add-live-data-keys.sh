#!/usr/bin/env bash
# Adds the HERE (travel times) and WeatherAPI.com (weather) keys to an existing Scoutzo deployment (re-runnable).
# Reads them from the API's user-secrets (Here:ApiKey, WeatherApi:ApiKey), stores them in Key Vault and points the API's
# Container App at them (Key Vault references + Here__ApiKey / WeatherApi__ApiKey). infra/main.bicep and provision.sh do
# the same for new deployments. Values never appear in arguments or logs. Needs `az login`.
#
#   scripts/azure/add-live-data-keys.sh
set -euo pipefail

RG="${RG:-quest-rg}"
PREFIX="${PREFIX:-quest}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
API_PROJECT="$ROOT/src/Host/Scoutzo.Api"
API_APP="$PREFIX-api"

az account show >/dev/null || { echo "Run: az login" >&2; exit 1; }
VAULT="$(az keyvault list -g "$RG" --query "[?starts_with(name, '${PREFIX}-kv-')].name | [0]" -o tsv)"
IDENTITY="$(az identity list -g "$RG" --query "[0].id" -o tsv)"
[[ -n "$VAULT" && -n "$IDENTITY" ]] || { echo "Key Vault or managed identity not found in $RG" >&2; exit 1; }
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT

secret_from_user_secrets() {
  (cd "$API_PROJECT" && dotnet user-secrets list 2>/dev/null) | sed -n "s/^$1 = //p" | head -1
}

put() { # key vault secret name, user-secrets key
  local value; value="$(secret_from_user_secrets "$2")"
  [[ -n "$value" ]] || { echo "No $2 in user-secrets; skipping $1" >&2; return 1; }
  printf '%s' "$value" > "$TMP/secret"
  az keyvault secret set --vault-name "$VAULT" --name "$1" --file "$TMP/secret" --output none
  rm -f "$TMP/secret"
  echo "Stored $1 in $VAULT"
}

put here-api-key 'Here:ApiKey'
put weatherapi-api-key 'WeatherApi:ApiKey'

URI="https://${VAULT}.vault.azure.net/secrets"
az containerapp secret set -g "$RG" -n "$API_APP" --output none --secrets \
  "here-api-key=keyvaultref:${URI}/here-api-key,identityref:${IDENTITY}" \
  "weatherapi-api-key=keyvaultref:${URI}/weatherapi-api-key,identityref:${IDENTITY}"
az containerapp update -g "$RG" -n "$API_APP" --output none \
  --set-env-vars "Here__ApiKey=secretref:here-api-key" "WeatherApi__ApiKey=secretref:weatherapi-api-key"
echo "The API now reads Here__ApiKey and WeatherApi__ApiKey from Key Vault (a new revision is rolling out)."
