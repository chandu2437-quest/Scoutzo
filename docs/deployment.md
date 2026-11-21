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
| Database | Azure SQL Database, serverless `GP_S_Gen5`, free offer | Pauses after 60 min idle; migrations run when the API starts |
| Secrets | Key Vault (RBAC) | `sql-connection-string`, `tmdb-token`, `google-places-key`, `zeptomail-api-key`, `admin-api-key`, `sql-admin-password` |
| Images | Azure Container Registry (Basic) | Tagged with the commit SHA |
| Logs | Log Analytics workspace | Container Apps console and system logs |

Everything is defined in `infra/main.bicep`.

## First-time setup

Prerequisites: an Azure subscription, Docker (OrbStack) for the first image build, `az login`, `gh auth login` (with the `workflow` scope), and local user-secrets
holding `Tmdb:ReadAccessToken` and `GooglePlaces:ApiKey` (the script copies them into Key Vault).

```bash
scripts/azure/provision.sh      # resources, secrets, first images, apps, GitHub OIDC + repo variables
scripts/azure/seed-catalog.sh   # loads the starter movie catalog into Azure SQL from this machine
```

Both scripts can be re-run safely. `provision.sh` reuses the stored SQL password and admin key.

## Continuous deployment

`.github/workflows/deploy.yml` runs after **CI** succeeds on a push to `main` (or by hand from the Actions tab):

1. Signs in to Azure with **OIDC**. No password is stored in GitHub. The Entra app `quest-github-deploy` trusts only
   this repository's `production` environment.
2. Builds both images on the GitHub runner and pushes them to Azure Container Registry, tagged with the commit SHA.
   (ACR Tasks / `az acr build` isn't allowed on new or free-trial subscriptions.)
3. Updates `quest-api`, then `quest-web`, to the new images.
4. Smoke-tests the public URL.

The workflow reads these repository **variables** (not secrets), set by `provision.sh`:
`AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `AZURE_RESOURCE_GROUP`, `ACR_NAME`, `API_APP`, `WEB_APP`.

## Operating notes

- **Cold starts:** both apps scale to zero and the database auto-pauses, so the first visit after a quiet spell can
  take 30–60 s. For a faster first page, set `minReplicas: 1` on `quest-web` (it then costs a little while idle).
- **Secrets:** rotate a key by updating it in Key Vault, then restart the app:
  `az containerapp revision restart -g quest-rg -n quest-api --revision <name>`.
  The Google Places key should be restricted to the Places API (New) (and Routes API when enabled) in Google Cloud.
- **Logs:** `az containerapp logs show -g quest-rg -n quest-api --follow`.
- **Admin endpoints** (TMDB imports) are only reachable inside the environment; use `seed-catalog.sh` for imports.
- **Costs:** set a budget alert on the resource group. Use the Azure SQL free offer while it fits, and Container Apps'
  monthly free grant. Google Places calls are billed by Google separately.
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
  with each new image, so a renamed setting ships together with the code that reads it.
