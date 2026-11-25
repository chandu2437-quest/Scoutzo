#!/usr/bin/env bash
# One-time (re-runnable) Azure setup for Scoutzo. Needs: `az login`, `gh auth login`, Docker not required.
#
#   scripts/azure/provision.sh
#
# Needs Docker (OrbStack or Docker Desktop) for the first image build.
# 1. Resource group + core resources (registry, Key Vault, Azure SQL, Container Apps environment) from infra/main.bicep.
# 2. Secrets into Key Vault: SQL connection string (generated password), TMDB token and Google Places key (read from
#    this machine's user-secrets), a new admin key. Values are never printed or written to the repo.
# 3. First images built in Azure (az acr build), then the two container apps.
# 4. GitHub → Azure sign-in without stored passwords (OIDC federated credential) and the repo variables the deploy
#    workflow (.github/workflows/deploy.yml) uses.
# 5. The reminder Worker (scripts/azure/add-worker.sh): hourly Container Apps Job + storage for its wake-up note.
set -euo pipefail

RG="${RG:-quest-rg}"
LOCATION="${LOCATION:-centralindia}"
PREFIX="${PREFIX:-quest}"
REPO="${REPO:-chandu2437-quest/Scoutzo}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
API_PROJECT="$ROOT/src/Host/Scoutzo.Api"
TMP="$(mktemp -d)"
chmod 700 "$TMP"
trap 'rm -rf "$TMP"' EXIT

step() { printf '\n==> %s\n' "$*"; }

az account show >/dev/null || { echo "Run: az login" >&2; exit 1; }
gh auth status >/dev/null 2>&1 || { echo "Run: gh auth login" >&2; exit 1; }
SUBSCRIPTION="$(az account show --query id -o tsv)"
TENANT="$(az account show --query tenantId -o tsv)"
ME="$(az ad signed-in-user show --query id -o tsv)"

step "Registering resource providers (first time only, can take a few minutes)"
for ns in Microsoft.App Microsoft.ContainerRegistry Microsoft.KeyVault Microsoft.Sql Microsoft.OperationalInsights Microsoft.ManagedIdentity; do
  az provider register --namespace "$ns" --wait >/dev/null
done

step "Resource group $RG in $LOCATION"
az group create --name "$RG" --location "$LOCATION" --output none

# Reuse the SQL admin password if a previous run stored it; otherwise generate one.
VAULT="$(az keyvault list -g "$RG" --query "[?starts_with(name, '${PREFIX}-kv-')].name | [0]" -o tsv 2>/dev/null || true)"
SQL_PASSWORD=""
if [[ -n "$VAULT" ]]; then
  SQL_PASSWORD="$(az keyvault secret show --vault-name "$VAULT" --name sql-admin-password --query value -o tsv 2>/dev/null || true)"
fi
if [[ -z "$SQL_PASSWORD" ]]; then
  SQL_PASSWORD="Q$(openssl rand -base64 32 | tr -dc 'A-Za-z0-9' | head -c 28)!7a"
fi
printf '{"sqlAdminPassword":{"value":"%s"}}' "$SQL_PASSWORD" > "$TMP/params.json"
printf '{"$schema":"https://schema.management.azure.com/schemas/2019-04-01/deploymentParameters.json#","contentVersion":"1.0.0.0","parameters":%s}' "$(cat "$TMP/params.json")" > "$TMP/params.json"

step "Core resources (registry, Key Vault, SQL, Container Apps environment)"
az deployment group create -g "$RG" -n quest-core --template-file "$ROOT/infra/main.bicep" \
  --parameters "@$TMP/params.json" prefix="$PREFIX" deployApps=false --output none
out() { az deployment group show -g "$RG" -n quest-core --query "properties.outputs.$1.value" -o tsv; }
REGISTRY="$(out registryName)"; VAULT="$(out vaultName)"; SQL_FQDN="$(out sqlServerFqdn)"; DB="$(out databaseName)"
API_APP="$(out apiName)"; WEB_APP="$(out webName)"

step "Key Vault access for you (to store the secrets)"
VAULT_ID="$(az keyvault show -n "$VAULT" --query id -o tsv)"
az role assignment create --assignee-object-id "$ME" --assignee-principal-type User \
  --role "Key Vault Secrets Officer" --scope "$VAULT_ID" --output none 2>/dev/null || true

secret_from_user_secrets() {
  (cd "$API_PROJECT" && dotnet user-secrets list 2>/dev/null) | sed -n "s/^$1 = //p" | head -1
}
put_secret() { # name, value (via a private temp file, so values never appear in process lists or logs)
  printf '%s' "$2" > "$TMP/secret"
  for _ in 1 2 3 4 5 6 7 8 9 10; do
    az keyvault secret set --vault-name "$VAULT" --name "$1" --file "$TMP/secret" --output none 2>/dev/null && { rm -f "$TMP/secret"; return 0; }
    sleep 15 # role assignments take a moment to apply
  done
  echo "Couldn't store secret $1" >&2; exit 1
}

step "Secrets"
put_secret sql-admin-password "$SQL_PASSWORD"
put_secret sql-connection-string "Server=tcp:${SQL_FQDN},1433;Database=${DB};User ID=questadmin;Password=${SQL_PASSWORD};Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
TMDB="$(secret_from_user_secrets 'Tmdb:ReadAccessToken')"; [[ -n "$TMDB" ]] || { echo "No Tmdb:ReadAccessToken in user-secrets" >&2; exit 1; }
put_secret tmdb-token "$TMDB"
GOOGLE="$(secret_from_user_secrets 'GooglePlaces:ApiKey')"
put_secret google-places-key "${GOOGLE:-not-configured}"
ZEPTO="$(secret_from_user_secrets 'ZeptoMail:ApiKey')"
put_secret zeptomail-api-key "${ZEPTO:-not-configured}"
HERE_KEY="$(secret_from_user_secrets 'Here:ApiKey')"
put_secret here-api-key "${HERE_KEY:-not-configured}"
WEATHER_KEY="$(secret_from_user_secrets 'WeatherApi:ApiKey')"
put_secret weatherapi-api-key "${WEATHER_KEY:-not-configured}"
MOVIEGLU_CLIENT="$(secret_from_user_secrets 'MovieGlu:Client')"
put_secret movieglu-client "${MOVIEGLU_CLIENT:-not-configured}"
MOVIEGLU_KEY="$(secret_from_user_secrets 'MovieGlu:Territories:US:ApiKey')"
put_secret movieglu-us-api-key "${MOVIEGLU_KEY:-not-configured}"
MOVIEGLU_AUTH="$(secret_from_user_secrets 'MovieGlu:Territories:US:Authorization')"
put_secret movieglu-us-authorization "${MOVIEGLU_AUTH:-not-configured}"
if ! az keyvault secret show --vault-name "$VAULT" --name admin-api-key --output none 2>/dev/null; then
  put_secret admin-api-key "$(openssl rand -hex 24)"
fi
unset SQL_PASSWORD TMDB GOOGLE ZEPTO HERE_KEY WEATHER_KEY MOVIEGLU_CLIENT MOVIEGLU_KEY MOVIEGLU_AUTH

step "Building the first images locally (linux/amd64) and pushing them to the registry"
# Built with local Docker rather than ACR Tasks (az acr build), which new and free-trial subscriptions don't allow.
TAG="initial-$(git -C "$ROOT" rev-parse --short HEAD)"
LOGIN_SERVER="$(out registryLoginServer)"
az acr login -n "$REGISTRY" --output none
docker buildx build --platform linux/amd64 -t "$LOGIN_SERVER/api:$TAG" -f "$ROOT/src/Host/Scoutzo.Api/Dockerfile" --push "$ROOT"
docker buildx build --platform linux/amd64 -t "$LOGIN_SERVER/web:$TAG" --push "$ROOT/web"

step "Container apps"
az deployment group create -g "$RG" -n quest-apps --template-file "$ROOT/infra/main.bicep" \
  --parameters "@$TMP/params.json" prefix="$PREFIX" deployApps=true \
  apiImage="$LOGIN_SERVER/api:$TAG" webImage="$LOGIN_SERVER/web:$TAG" --output none
WEB_URL="$(az deployment group show -g "$RG" -n quest-apps --query properties.outputs.webUrl.value -o tsv)"

step "GitHub → Azure sign-in (OIDC, no stored passwords)"
APP_NAME="quest-github-deploy"
CLIENT_ID="$(az ad app list --display-name "$APP_NAME" --query '[0].appId' -o tsv)"
if [[ -z "$CLIENT_ID" ]]; then
  CLIENT_ID="$(az ad app create --display-name "$APP_NAME" --query appId -o tsv)"
fi
az ad sp show --id "$CLIENT_ID" --output none 2>/dev/null || az ad sp create --id "$CLIENT_ID" --output none
# The deploy job runs in the GitHub "production" environment, so that is the identity GitHub presents.
SUBJECT="repo:${REPO}:environment:production"
if ! az ad app federated-credential list --id "$CLIENT_ID" --query "[?subject=='$SUBJECT']" -o tsv | grep -q .; then
  printf '{"name":"github-production","issuer":"https://token.actions.githubusercontent.com","subject":"%s","audiences":["api://AzureADTokenExchange"]}' "$SUBJECT" > "$TMP/fic.json"
  az ad app federated-credential create --id "$CLIENT_ID" --parameters "@$TMP/fic.json" --output none
fi
SP_ID="$(az ad sp show --id "$CLIENT_ID" --query id -o tsv)"
az role assignment create --assignee-object-id "$SP_ID" --assignee-principal-type ServicePrincipal \
  --role Contributor --scope "$(az group show -n "$RG" --query id -o tsv)" --output none 2>/dev/null || true

for kv in "AZURE_CLIENT_ID=$CLIENT_ID" "AZURE_TENANT_ID=$TENANT" "AZURE_SUBSCRIPTION_ID=$SUBSCRIPTION" \
          "AZURE_RESOURCE_GROUP=$RG" "ACR_NAME=$REGISTRY" "API_APP=$API_APP" "WEB_APP=$WEB_APP"; do
  gh variable set "${kv%%=*}" --repo "$REPO" --body "${kv#*=}"
done

step "The reminder Worker (hourly job + its wake-up note)"
RG="$RG" PREFIX="$PREFIX" REPO="$REPO" "$ROOT/scripts/azure/add-worker.sh"

step "Done"
echo "Web app: $WEB_URL"
echo "The first request after idle can take ~30-60 s: the apps scale from zero and the database resumes from pause."
echo "Next: load the movie catalog with scripts/azure/seed-catalog.sh"
