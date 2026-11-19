# BingeRadar web

Next.js frontend for BingeRadar. Project-wide context and rules live in the repository's root `AGENTS.md`.

## Run locally

```bash
# 1. Start the API (from the repo root)
dotnet run --project src/Host/BingeRadar.Api     # http://localhost:5080

# 2. Start the web app
cd web
npm install
npm run dev                                       # http://localhost:3000
```

The API URL defaults to `http://localhost:5080`. To change it, copy `.env.example` to `.env.local`.

## Scripts

| Script | What it does |
|---|---|
| `npm run dev` | Dev server with hot reload |
| `npm run gen:api` | Regenerates `src/lib/api/schema.d.ts` from the running API's OpenAPI document |
| `npm run typecheck` | Generates route types and runs `tsc` |
| `npm run lint` | ESLint |
| `npm run build` | Production build (does not need the API) |

## Pages

| Route | Backed by |
|---|---|
| `/` | Static landing page; feed rows are placeholders until Discovery exists |
| `/browse` | `GET /api/catalog/items`, `/kinds`, `/vocabularies/genre/terms`. Filters, sort and page live in the URL |
| `/title/[id]` | `GET /api/catalog/items/{id}`, `/vocabularies`. "Where to watch" is a placeholder until Availability exists |
