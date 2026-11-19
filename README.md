# BingeRadar

Global movie & series discovery: where to watch by country, release calendars, alerts and AI-powered search.

## Architecture: modular monolith

One deployable ASP.NET Core 10 API, split into independent **modules**. Each module owns its data,
its endpoints and its logic, and talks to other modules only through their public **Contracts**.
Any module can later be extracted into its own service without rewriting the others.

```
src/
├── BuildingBlocks/
│   ├── BingeRadar.SharedKernel      tiny shared types (integration events, paging). No dependencies.
│   └── BingeRadar.BuildingBlocks    plumbing: module system (IModule), later outbox, persistence, security
├── Host/
│   └── BingeRadar.Api               wires modules together. No business logic.
└── Modules/
    └── <Name>/
        ├── BingeRadar.Modules.<Name>.Contracts   public: interfaces, DTOs, integration events
        └── BingeRadar.Modules.<Name>             private: Domain/ Application/ Infrastructure/ Endpoints/
tests/
└── BingeRadar.ArchitectureTests     fails the build if a module reaches into another module's internals
```

| Module | Responsibility |
|---|---|
| Catalog | Titles of every content kind, external ids, taxonomy terms (genres, moods, AI tags) |
| Availability | Title × provider × country × access type over time, with change history |
| Releases | Theatrical and OTT release events per country; calendars |
| Ingestion | Adapters for TMDB, Watchmode, ... Writes to other modules via their Contracts |
| Enrichment | AI tagging and embeddings |
| Discovery | Search, natural-language search, recommendations |
| Users | Profiles, preferences, markets, owned streaming services |
| Watchlists | Saved titles |
| Notifications | Alert rules and delivery |

### Rules (enforced by `tests/BingeRadar.ArchitectureTests`)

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
| 2. Bare-bones APIs | Every MVP endpoint exists with its contract, returning stub data (spec in AGENTS.md) | next |
| 3. Real implementation | SQL Server, TMDB/OTT ingestion, outbox events, AI, auth: module by module | later |

## Run

Requires the .NET 10 SDK.

```bash
dotnet build
dotnet test
dotnet run --project src/Host/BingeRadar.Api     # http://localhost:5080/health, /openapi/v1.json
```
