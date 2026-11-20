#!/usr/bin/env bash
# One-time local setup. Safe to re-run.
#  - creates .env with a random SQL Server SA password (git-ignored, read by docker-compose.yml)
#  - stores the API's local secrets with dotnet user-secrets (outside the repo):
#      ConnectionStrings:BingeRadar   -> the local SQL Server container
#      Admin:ApiKey                   -> random key for /api/admin/* (sent as the X-Admin-Key header)
#  - tells you how to add the TMDB token if it is missing
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
API="src/Host/BingeRadar.Api"

if [[ ! -f .env ]]; then
  # Upper, lower, digit and symbol: satisfies SQL Server's password policy.
  printf 'MSSQL_SA_PASSWORD=Br7%s!\n' "$(openssl rand -hex 12)" > .env
  echo "Created .env with a random SQL Server password."
fi
PASSWORD="$(sed -n 's/^MSSQL_SA_PASSWORD=//p' .env)"
[[ -n "$PASSWORD" ]] || { echo "MSSQL_SA_PASSWORD is missing from .env" >&2; exit 1; }

secrets() { dotnet user-secrets --project "$API" "$@"; }

secrets set "ConnectionStrings:BingeRadar" \
  "Server=localhost,1433;Database=BingeRadar;User Id=sa;Password=$PASSWORD;TrustServerCertificate=True;Encrypt=True" >/dev/null
echo "Saved ConnectionStrings:BingeRadar in user-secrets."

if ! secrets list | grep -q '^Admin:ApiKey = '; then
  secrets set "Admin:ApiKey" "$(openssl rand -hex 24)" >/dev/null
  echo "Generated Admin:ApiKey in user-secrets (see it with: dotnet user-secrets list --project $API)."
fi

if secrets list | grep -q '^Tmdb:ReadAccessToken = '; then
  echo "TMDB token: found."
else
  echo
  echo "TMDB token: missing. Get the 'API Read Access Token' from https://www.themoviedb.org/settings/api, then run:"
  echo "  dotnet user-secrets set Tmdb:ReadAccessToken \"<token>\" --project $API"
fi

echo
echo "Next: docker compose up -d   then   dotnet run --project $API   (migrations apply on startup)"
