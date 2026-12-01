#!/usr/bin/env bash
# Adds the reminder Worker to an existing Scoutzo deployment (re-runnable). Needs `az login` with rights to create role
# assignments (Owner or User Access Administrator on the resource group), `gh auth login`, and Docker.
#
#   scripts/azure/add-worker.sh
#
# 1. Builds the Worker image (linux/amd64) and pushes it to the registry.
# 2. Deploys infra/worker.bicep: storage account + "worker" container for the wake-up note, blob access for the apps'
#    identity, and the hourly Container Apps Job.
# 3. Tells the API where the note is (it nudges the Worker when reminders or plans with reminders change).
# 4. Sets the WORKER_JOB repository variable, so .github/workflows/deploy.yml updates the job's image on every deploy.
set -euo pipefail

RG="${RG:-quest-rg}"
PREFIX="${PREFIX:-quest}"
REPO="${REPO:-chandu2437-quest/Scoutzo}"
PUBLIC_URL="${PUBLIC_URL:-https://scoutzo.app}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"

step() { printf '\n==> %s\n' "$*"; }

az account show >/dev/null || { echo "Run: az login" >&2; exit 1; }
gh auth status >/dev/null 2>&1 || { echo "Run: gh auth login" >&2; exit 1; }

REGISTRY="$(az acr list -g "$RG" --query '[0].name' -o tsv)"
LOGIN_SERVER="$(az acr show -n "$REGISTRY" --query loginServer -o tsv)"
API_APP="$PREFIX-api"
TAG="worker-$(git -C "$ROOT" rev-parse --short HEAD)"

step "Building the Worker image and pushing it to $REGISTRY"
az acr login -n "$REGISTRY" --output none
docker buildx build --platform linux/amd64 -t "$LOGIN_SERVER/worker:$TAG" -f "$ROOT/src/Host/Scoutzo.Worker/Dockerfile" --push "$ROOT"

step "Storage for the wake-up note, and the hourly Worker job"
az deployment group create -g "$RG" -n quest-worker --template-file "$ROOT/infra/worker.bicep" \
  --parameters prefix="$PREFIX" workerImage="$LOGIN_SERVER/worker:$TAG" publicUrl="$PUBLIC_URL" --output none
out() { az deployment group show -g "$RG" -n quest-worker --query "properties.outputs.$1.value" -o tsv; }
WORKER_JOB="$(out workerName)"

step "Pointing the API at the wake-up note and its durable cache"
az containerapp update -g "$RG" -n "$API_APP" \
  --set-env-vars "Reminders__WakeupBlobUri=$(out wakeupBlobUri)" "DurableCache__BlobPrefixUri=$(out cacheBlobPrefixUri)" \
  "AZURE_CLIENT_ID=$(out identityClientId)" --output none

gh variable set WORKER_JOB --repo "$REPO" --body "$WORKER_JOB"

step "Done"
echo "Job $WORKER_JOB runs hourly. Start one run now with: az containerapp job start -g $RG -n $WORKER_JOB"
echo "Runs and logs: az containerapp job execution list -g $RG -n $WORKER_JOB -o table"
