#!/usr/bin/env bash
# Imports a starter catalog from TMDB: the most popular movies and series in each focus language.
# Needs the API running with a database and TMDB token configured (see scripts/dev-setup.sh).
# Usage: scripts/import-starter-catalog.sh [pages-per-language-and-type]   (default 2 = up to 40 titles each)
# Re-running is safe: existing titles are refreshed, not duplicated.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
API_URL="${BINGERADAR_API_URL:-http://localhost:5080}"
PAGES="${1:-2}"
LANGUAGES=(te hi ta ml ko en)

KEY="${BINGERADAR_ADMIN_KEY:-$(dotnet user-secrets list --project "$ROOT/src/Host/BingeRadar.Api" | sed -n 's/^Admin:ApiKey = //p')}"
[[ -n "$KEY" ]] || { echo "No admin key: run scripts/dev-setup.sh or set BINGERADAR_ADMIN_KEY." >&2; exit 1; }

for lang in "${LANGUAGES[@]}"; do
  for type in movie tv; do
    printf '%-3s %-6s ' "$lang" "$type"
    curl -sS --fail-with-body -X POST "$API_URL/api/admin/ingestion/tmdb/discover" \
      -H "X-Admin-Key: $KEY" -H "Content-Type: application/json" \
      -d "{\"mediaType\":\"$type\",\"originalLanguage\":\"$lang\",\"pages\":$PAGES}" \
      | grep -o '"created":[0-9]*,"updated":[0-9]*,"unchanged":[0-9]*,"notFound":[0-9]*,"failed":[0-9]*' \
      || { echo; echo "Import failed (is the API running at $API_URL?)" >&2; exit 1; }
  done
done
