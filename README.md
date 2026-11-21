# Scoutzo

Global movie & series discovery: where to watch by country, release calendars, alerts and AI-powered search.

## Architecture: modular monolith

One deployable ASP.NET Core 10 API, split into independent **modules**. Each module owns its data,
its endpoints and its logic, and talks to other modules only through their public **Contracts**.
Any module can later be extracted into its own service without rewriting the others.

```
src/
├── BuildingBlocks/
│   ├── Scoutzo.SharedKernel      tiny shared types (integration events, paging). No dependencies.
│   └── Scoutzo.BuildingBlocks    plumbing: module system (IModule), later outbox, persistence, security
├── Host/
│   └── Scoutzo.Api               wires modules together. No business logic.
└── Modules/
    └── <Name>/
        ├── Scoutzo.Modules.<Name>.Contracts   public: interfaces, DTOs, integration events
        └── Scoutzo.Modules.<Name>             private: Endpoints/ Managers/ BusinessObjects/ DataObjects/ Repositories/ ExternalServices/ (docs/architecture.md)
tests/
└── Scoutzo.ArchitectureTests     fails the build if a module reaches into another module's internals
```

| Module | Responsibility |
|---|---|
| Catalog | Titles of every content kind, external ids, taxonomy terms (genres, moods, AI tags) |
| Availability | Title × provider × country × access type over time, with change history |
| Releases | Theatrical and OTT release events per country; calendars |
| Ingestion | Adapters for TMDB, Watchmode, ... Writes to other modules via their Contracts |
| Enrichment | AI tagging and embeddings |
| Discovery | Search, natural-language search, recommendations |
| Users | Accounts (ASP.NET Core Identity), profiles, preferences |
| Collections | Saved titles and experiences in named collections |
| Plans | Plans with dated, ordered steps (ideas, titles, your own) |
| Experiences | Things to do, tagged by occasion (After Work, Weekend, Movie Night, ...) |
| Notifications | Alert rules and delivery |

### Rules (enforced by `tests/Scoutzo.ArchitectureTests`)

1. A module may reference another module's **Contracts** project, never its implementation project.
2. Contracts projects depend only on SharedKernel and other Contracts (no EF Core, no ASP.NET).
3. Each module has exactly one `IModule` whose `Name` is the lowercase module name (also its DB schema).
4. Every module is registered in the host.

### Adding a module

```bash
scripts/new-module.sh Concierge "Conversational movie assistant"
```

This creates both projects with the standard folders, adds them to the solution, references the module
from the host and registers it in `Program.cs`.

## Build plan

| Layer | What | Status |
|---|---|---|
| 1. Structure | Solution, modules, boundaries, host wiring, architecture tests | ✅ done |
| 2. Bare-bones APIs | Every MVP endpoint exists with its contract, returning stub data (spec in AGENTS.md) | partly done |
| 3. Real implementation | SQL Server, TMDB/OTT ingestion, outbox events, AI, auth: module by module | Catalog + TMDB in progress |

## Run

Requires the .NET 10 SDK.

```bash
dotnet build
dotnet test
dotnet run --project src/Host/Scoutzo.Api     # http://localhost:5080/health, /openapi/v1.json
```

Without a database the API serves built-in sample data. To use a real database and real titles:

1. Install [OrbStack](https://orbstack.dev) (`brew install --cask orbstack`) or Docker Desktop.
2. `scripts/dev-setup.sh`: creates `.env` (random SQL password, git-ignored) and stores the connection string
   and an admin key in .NET user-secrets (outside the repo).
3. Get a TMDB "API Read Access Token" at <https://www.themoviedb.org/settings/api>, then
   `dotnet user-secrets set Tmdb:ReadAccessToken "<token>" --project src/Host/Scoutzo.Api`.
4. `docker compose up -d`, then `dotnet run --project src/Host/Scoutzo.Api` (migrations apply on startup).
5. `scripts/import-starter-catalog.sh` imports popular Telugu, Hindi, Tamil, Malayalam, Korean and English titles.

Single titles: `POST /api/admin/ingestion/tmdb/{movie|tv}/{tmdbId}` with header `X-Admin-Key`.
