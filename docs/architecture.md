# Scoutzo API architecture

One API, built as a **modular monolith**: independent modules (Catalog, Plans, Discovery, …) deployed together today, each
of which can be moved into its own service later without rewriting it. Inside every module, code is split into the same
**layers**. The architecture tests (`tests/Scoutzo.ArchitectureTests`) enforce both, so the build fails if anyone breaks them.

## Modules

```
src/Modules/<Name>/
├── Scoutzo.Modules.<Name>.Contracts   PUBLIC: what other modules may call (interfaces, records, enums, events)
└── Scoutzo.Modules.<Name>             PRIVATE: everything else, in the layers below
```

- A module references other modules' **Contracts** only, never their implementation (`ModuleBoundaryTests`).
- Each module owns its **database schema** (`catalog`, `plans`, `users`, …) and never reads another module's tables.
- Create a module with `scripts/new-module.sh <Name> "<purpose>"`: it sets up the layers and registers the module.

## Layers inside a module

```
Scoutzo.Modules.<Name>/
├── <Name>Module.cs     registration only: which repository / external service / manager to use
├── Endpoints/          HTTP: bind and check the request shape → call a manager → map the outcome to a status code
│   ├── Dtos/           the API's request/response records ("…Dto"; OpenAPI names drop the suffix)
│   └── Mappings/       explicit DTO ⇄ business object mappings (ToDto / ToModel), compiler-checked
├── Managers/           business logic and rules (validation, limits, ownership, ranking, orchestration)
├── BusinessObjects/    the data managers work with and return; never serialized to the API
├── Repositories/       the only code that touches the database (EF Core DbContext, queries, migrations, seed data)
├── DataObjects/        table rows (EF entities): plain data, used only inside Repositories
└── ExternalServices/   clients for outside APIs (Google Places, TMDB, ZeptoMail, Claude later)
```

Who may use whom (`LayerTests`):

| Layer | May use | Must not use |
|---|---|---|
| Endpoints | Managers, BusinessObjects (to map), their own Dtos | Repositories, DataObjects, ExternalServices, EF Core |
| Endpoints/Dtos | Contracts records/enums, SharedKernel | BusinessObjects and every deeper layer, EF Core |
| Managers | Repositories, ExternalServices, BusinessObjects, other modules' Contracts | DataObjects, EF Core, Endpoints |
| BusinessObjects | Contracts, SharedKernel | every other layer, EF Core |
| Repositories | DataObjects, BusinessObjects, EF Core | Managers, Endpoints, ExternalServices |
| DataObjects | Contracts (enums) | every other layer |
| ExternalServices | BusinessObjects, Contracts | Repositories, DataObjects, Managers, Endpoints, EF Core |

Three more rules:

- **The API speaks DTOs only.** No endpoint accepts or returns a business object, anywhere in the shape (`ApiShapeTests`
  walks every endpoint's request and response types). Contract records (`ExperienceSummary`, `PlaceCandidate`, …) may
  appear in DTOs: they are already the cross-module DTOs and carry no business logic.

- **Contracts are implemented by managers.** When another module calls `ICatalogQueries`, `IPlacesProvider`, `IEmailSender`, …,
  the call lands in a manager, where the rules live (`Contract_implementations_are_managers`).
- **Repositories return business objects**, never data objects. Where a module works without a database (tests, local
  development), it has a second repository: in-memory sample data (`SampleCatalogRepository`, `SampleAvailabilityRepository`,
  the Experiences seed source) or an empty one that never invents data (`EmptyReleasesRepository`,
  `EmptyPreferencesRepository`). The module class picks one at resolve time.

**One documented exception:** accounts use ASP.NET Core Identity, whose `UserManager` / `SignInManager` *are* the account
store (they wrap the users tables) and work with the user row type. So the Users managers may use the `ScoutzoUser` data
object, and only that one. Wrapping Identity again would add code without adding safety.

### Example: saving a plan

```
PUT /api/plans/{id}         PlansEndpoints      validate shape, current user → PlansManager.UpdateAsync
                            PlansManager        owner check, dates/time-zone rules, limits → PlanRecord changes
                            IPlansRepository    load PlanRecord / save it back (rows synced, RowVersion checked)
                            PlansDbContext      SQL Server, plans schema
```

### Adding a feature

1. API shapes in **Endpoints/Dtos** (`…Dto` records) with their mappings in **Endpoints/Mappings**; the data the manager works
   with in **BusinessObjects** (plus `…Record` types for stored data).
2. Rules in a **Manager**. Need data? Add a method to the module's repository interface. Need an outside API? Add or
   extend a client in **ExternalServices** behind an interface.
3. Data access in the **Repository** (and a migration under `Repositories/Migrations` if the schema changes:
   `dotnet ef migrations add <Name> -p src/Modules/<Name>/Scoutzo.Modules.<Name> -s src/Host/Scoutzo.Api -o Repositories/Migrations`).
4. A thin **Endpoint**: DTO in → `ToModel()` → manager → `ToDto()` out.
5. Something other modules need? Put it in **Contracts** (async methods, records) and implement it in the manager.

## Data access

All queries are **EF Core LINQ** in the repositories (packages: `Microsoft.EntityFrameworkCore.SqlServer`, plus Identity's and
Data Protection's EF stores). No SQL strings in code and **no stored procedures**: LINQ is compile-checked, always
parameterized (no SQL injection), and lives in one place per module. Set-based changes use `ExecuteUpdateAsync` /
`ExecuteDeleteAsync` (one statement, no row loading). Schema changes are EF migrations (`Repositories/Migrations`), applied at
startup per module schema. If a query ever needs hand-written SQL (SQL Server `VECTOR` search, a heavy report), it stays in
that module's repository via EF's parameterized `FromSql` (or Dapper for a read-heavy path); managers and endpoints don't change.

## Moving a module to its own service later

The structure is designed so this stays mechanical:

| Already true | Why it matters |
|---|---|
| Each module owns its schema; no cross-module joins | Its tables can move to their own database as they are |
| Modules call each other only through Contracts | Replace the in-process implementation with an HTTP/gRPC client implementing the same interface |
| Contracts are remote-ready: async methods only, no properties, records/enums for data (`ContractTests`) | That client is a drop-in: callers don't change |
| Managers depend on repository / client interfaces | The extracted service keeps its managers as they are |
| The web app calls one API base URL | A gateway (YARP or Azure Container Apps routing) can send `/api/<module>/*` to the new service |

Steps to extract module **X**:

1. Give X its own host project (a small ASP.NET Core app registering only `XModule`) and container.
2. In the remaining API, register an HTTP client implementing X's Contracts instead of X's managers.
3. Point X's repositories at its own database (copy the `x` schema across).
4. Route `/api/x/*` to the new service in the gateway.
5. Replace cookie auth between services with tokens (the web app keeps its cookie; services trust a signed token).
6. Move in-process events to the outbox + Azure Service Bus (the outbox per module is already the plan).

Likely first candidates: **Ingestion** (TMDB imports, nightly syncs), **Notifications** (emails, reminders),
**Discovery** (places and AI) if their load grows. Don't split early: one process is faster and cheaper until a module
truly needs to scale, deploy or fail on its own.

## Growing without slowing down

Speed comes from how data is loaded, not from splitting services:

- Pages stream: the shell first, sections fill in as they load (Next.js Suspense); places load when scrolled into view.
- Public lists are cached (`"use cache"` in the web app); personal data never is.
- Every list is paged and limited. Repositories select only the columns a screen needs.
- Next steps as data grows: Redis for shared hot data, a background Worker to precompute heavy rows, indexes checked
  against real queries, Application Insights for slow endpoints. Because all data access is in repositories, adding a
  cache is one change per module.

## Subscriptions later

A `Subscriptions` (billing) module will own plans (Free / Plus), what each allows (saved plans, searches per day, extra
data, AI calls), usage counters and the payment provider. Other modules ask it through a contract, from their **managers**
(e.g. `PlansManager` before saving a plan, `NearbyPlacesManager` before a search). Today's per-user limits
(`Plans:Limits`, `Collections:Limits`) are the hooks it will replace. Limits are always enforced in the API, never only
in the web app.
