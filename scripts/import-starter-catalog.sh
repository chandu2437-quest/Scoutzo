#!/usr/bin/env bash
# Imports a starter catalog from TMDB: what's in cinemas now and soon in each market, and what has a recent or
# upcoming streaming date there (with release dates),
# then the most popular movies and series in each focus language.
# Needs the API running with a database and TMDB token configured (see scripts/dev-setup.sh).
# Usage: scripts/import-starter-catalog.sh [pages-per-language-and-type]   (default 2 = up to 40 titles each)
# Re-running is safe: existing titles are refreshed, not duplicated.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
API_URL="${SCOUTZO_API_URL:-http://localhost:5080}"
PAGES="${1:-2}"
LANGUAGES=(te hi ta ml ko en)

KEY="${SCOUTZO_ADMIN_KEY:-$(dotnet user-secrets list --project "$ROOT/src/Host/Scoutzo.Api" | sed -n 's/^Admin:ApiKey = //p')}"
[[ -n "$KEY" ]] || { echo "No admin key: run scripts/dev-setup.sh or set SCOUTZO_ADMIN_KEY." >&2; exit 1; }

MARKETS=(IN US)

post() {
  curl -sS --fail-with-body -X POST "$API_URL/api/admin/ingestion/tmdb/$1" \
    -H "X-Admin-Key: $KEY" -H "Content-Type: application/json" -d "$2" \
    | grep -o '"created":[0-9]*,"updated":[0-9]*,"unchanged":[0-9]*,"notFound":[0-9]*,"failed":[0-9]*' \
    || { echo; echo "Import failed (is the API running at $API_URL?)" >&2; exit 1; }
}

for country in "${MARKETS[@]}"; do
  printf '%-10s ' "cinemas $country"
  post theatrical "{\"country\":\"$country\",\"pages\":$PAGES}"
done

# Recent and upcoming streaming (digital) release dates per market: "New on streaming" and "Coming to streaming".
for country in "${MARKETS[@]}"; do
  printf '%-10s ' "streaming $country"
  post streaming "{\"country\":\"$country\",\"pages\":3}"
done

for lang in "${LANGUAGES[@]}"; do
  for type in movie tv; do
    printf '%-10s ' "$lang $type"
    post discover "{\"mediaType\":\"$type\",\"originalLanguage\":\"$lang\",\"pages\":$PAGES}"
  done
done
