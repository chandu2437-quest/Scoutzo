# Deploying Scoutzo to Azure

Region: **Central India** (`centralindia`). Resource group: `quest-rg`.

```
Browser ──HTTPS──► quest-web (Container App, public)  ──http──► quest-api (Container App, internal only)
                                                                     │
                       Key Vault (secrets) ◄── managed identity ─────┤
                       Container Registry (images) ◄─────────────────┤
                                                                     ▼
                                                    Azure SQL Database (serverless, auto-pause)
```

| Piece | Azure resource | Notes |
|---|---|---|
| Web app | Container App `quest-web` (public HTTPS) | Next.js standalone server (`web/Dockerfile`), scales 0–3 |
| API | Container App `quest-api` (**internal** ingress) | .NET 10 (`src/Host/Scoutzo.Api/Dockerfile`), scales 0–2; only the web app can call it |
| Worker | Container Apps **Job** `quest-worker`, hourly (cron, UTC) | .NET 10 (`src/Host/Scoutzo.Worker/Dockerfile`, `--once`): sends due plan reminders, then exits; 0.25 vCPU |
| Wake-up note | Storage account `questst…` (Entra sign-in only), blob `worker/reminders.json` | When the Worker next needs the database; read first, so idle hours never wake it |
| Database | Azure SQL Database, serverless `GP_S_Gen5`, free offer | Pauses after 60 min idle; migrations run when the API starts |
| Secrets | Key Vault (RBAC) | `sql-connection-string`, `tmdb-token`, `google-places-key`, `zeptomail-api-key`, `admin-api-key`, `sql-admin-password` |
| Images | Azure Container Registry (Basic) | Tagged with the commit SHA |
| Logs | Log Analytics workspace | Container Apps console and system logs |

Everything is defined in `infra/main.bicep`, except the Worker and its storage: `infra/worker.bicep`.

## First-time setup

Prerequisites: an Azure subscription, Docker (OrbStack) for the first image build, `az login`, `gh auth login` (with the `workflow` scope), and local user-secrets
holding `Tmdb:ReadAccessToken` and `GooglePlaces:ApiKey` (the script copies them into Key Vault).

```bash
scripts/azure/provision.sh      # resources, secrets, first images, apps, GitHub OIDC + repo variables
scripts/azure/seed-catalog.sh   # loads the starter movie catalog into Azure SQL from this machine
scripts/azure/add-worker.sh     # (run by provision.sh) the reminder Worker job + its wake-up note; re-runnable
```

**Adding the Worker to the existing deployment** (once, after the Sprint 4 code is deployed): `scripts/azure/add-worker.sh`.
It needs rights to create a role assignment (Owner or User Access Administrator on `quest-rg`). It builds and pushes the
Worker image, deploys `infra/worker.bicep`, gives the API `Reminders__WakeupBlobUri` and `AZURE_CLIENT_ID`, and sets the
`WORKER_JOB` repository variable so later deploys update the job.

Both scripts can be re-run safely. `provision.sh` reuses the stored SQL password and admin key.

## Continuous deployment

`.github/workflows/deploy.yml` runs after **CI** succeeds on a push to `main` (or by hand from the Actions tab):

1. Signs in to Azure with **OIDC**. No password is stored in GitHub. The Entra app `quest-github-deploy` trusts only
   this repository's `production` environment.
2. Builds both images on the GitHub runner and pushes them to Azure Container Registry, tagged with the commit SHA.
   (ACR Tasks / `az acr build` isn't allowed on new or free-trial subscriptions.)
3. Updates `quest-api`, then `quest-web`, to the new images; then the Worker job's image (once `WORKER_JOB` is set).
4. Smoke-tests the public URL.

The workflow reads these repository **variables** (not secrets), set by `provision.sh`:
`AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `AZURE_RESOURCE_GROUP`, `ACR_NAME`, `API_APP`, `WEB_APP`
(and `WORKER_JOB`, set by `add-worker.sh`).

## Operating notes

- **Cold starts:** both apps scale to zero and the database auto-pauses, so the first visit after a quiet spell can
  take 30–60 s. For a faster first page, set `minReplicas: 1` on `quest-web` (it then costs a little while idle).
- **Secrets:** rotate a key by updating it in Key Vault, then restart the app:
  `az containerapp revision restart -g quest-rg -n quest-api --revision <name>`.
  The Google Places key should be restricted to the Places API (New) (and Routes API when enabled) in Google Cloud.
- **Logs:** `az containerapp logs show -g quest-rg -n quest-api --follow`.
- **Worker:** runs: `az containerapp job execution list -g quest-rg -n quest-worker -o table`; run now:
  `az containerapp job start -g quest-rg -n quest-worker`. An hour with nothing due reads only the wake-up note; the
  database is opened when a reminder can be due within the hour, when the API nudged it (reminders turned on, or a plan
  with reminders changed), and at least once a day. Each of those keeps the database awake until its auto-pause delay
  (60 min) passes, which counts against the SQL free offer; lowering `autoPauseDelay` (minimum 15 min) makes each wake
  cheaper.
- **Admin endpoints** (TMDB imports) are only reachable inside the environment; use `seed-catalog.sh` for imports.
- **Costs:** set a budget alert on the resource group. Use the Azure SQL free offer while it fits, and Container Apps'
  monthly free grant. Google Places calls are billed by Google separately.
- **SQL free offer limits** (learned 2026-11-23): the allowance is 100,000 vCore-seconds a month, about **55 hours awake**
  at the 0.5 vCore minimum. A request at least once an hour keeps the database awake (60-minute auto-pause), so steady
  traffic uses the allowance up in days.
  - **What happened:** crawler traffic from 21 November ran it out by 04:21 UTC on the 23rd. The database then paused
    until 1 December (`freeLimitExhaustionBehavior: AutoPause`), and sign-in, plans and reminders failed while pages still
    loaded.
  - **Defences:** `robots.txt` (crawlers stay off everything but `/`), the web proxy's per-visitor rate limit, and the
    in-memory idea list (`Experiences:CacheMinutes`).
  - **Check status:** `az sql db show -g quest-rg -s <server> -n questdb --query "{status:status, exhaustion:freeLimitExhaustionBehavior}"`.
  - **Pay to keep it running:** in the portal, questdb → Compute + storage → "Continue using database with additional
    charges" (or `az sql db update … --free-limit-exhaustion-behavior BillOverUsage`).
- **Domain:** `scoutzo.app` and `www.scoutzo.app` (DNS at Cloudflare) point to `quest-web` with free Azure managed
  certificates (renewed automatically). Records: `A @ → <environment static IP>`, `CNAME www → <quest-web FQDN>`, and
  `TXT asuid` / `TXT asuid.www` = the app's `customDomainVerificationId`. Keep the Cloudflare proxy off ("DNS only")
  while a certificate is issued or renewed; if you turn it on later, use SSL mode "Full (strict)". `.app` domains are
  HTTPS-only. Bound with `az containerapp hostname add` + `hostname bind --environment quest-env`
  (`--validation-method HTTP` for the root, `CNAME` for www).
- **Email (ZeptoMail):** the API reads `ZeptoMail__ApiKey` (Key Vault secret `zeptomail-api-key`) and builds links from
  `App__PublicUrl` (set by the deploy workflow; repository variable `PUBLIC_URL` overrides `https://scoutzo.app`).
  Apps provisioned before email existed need the secret wired once:
  ```bash
  VAULT=$(az keyvault list -g quest-rg --query "[?starts_with(name,'quest-kv-')].name|[0]" -o tsv)
  az keyvault secret set --vault-name "$VAULT" -n zeptomail-api-key --file <file-with-the-token>
  ID=$(az identity show -g quest-rg -n quest-apps-id --query id -o tsv)
  az containerapp secret set -g quest-rg -n quest-api --secrets \
    "zeptomail-api-key=keyvaultref:https://$VAULT.vault.azure.net/secrets/zeptomail-api-key,identityref:$ID"
  az containerapp update -g quest-rg -n quest-api --set-env-vars "ZeptoMail__ApiKey=secretref:zeptomail-api-key"
  ```
  DNS for sending: ZeptoMail's DKIM `TXT` and bounce `CNAME` records, plus `_dmarc` `TXT`, in Cloudflare (proxy off).
- **App settings** (env vars) are set by `infra/main.bicep` on first provisioning and re-applied by the deploy workflow
  with each new image, so a renamed setting ships together with the code that reads it. They carry only secrets
  (Key Vault references), per-deployment addresses and `ASPNETCORE_ENVIRONMENT` / `DOTNET_ENVIRONMENT` (bicep
  `appEnvironment`: `Production`, or `Staging` for a UAT deployment). Everything else, feature flags included, is in
  `config/appsettings*.json` (see AGENTS.md → Settings).
