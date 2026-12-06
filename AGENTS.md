# Scoutzo: project context for AI coding assistants

Read this whole file before making changes. It records the product, the decisions already made,
the architecture rules, the current state and the spec for the next step.

---

## 1. Product

**Product name: Scoutzo** (shown in the UI; domain `scoutzo.app`). Projects, namespaces and folders use `Scoutzo` too
(renamed from the working names Quest/BingeRadar on 2026-11-21). Kept on purpose: the Azure resource names (`quest-rg`,
`quest-web`, `quest-api`, ...; Azure can't rename them), the editorial provider id `"quest"` and the `quest-experience:` seed-id
prefix (stored data and stable idea ids), the local Docker volume `bingeradar_sqlserver-data`. The GitHub repo is `chandu2437-quest/Scoutzo`.

**Direction (2026-11):** Scoutzo is growing from movie/series discovery into an **experience discovery & planning platform**
("Make your free time count": after work, weekends, movie night, date night, stay in, vacations). The **plan v3** spec,
merged with this codebase (module mapping, data model, endpoints, scoring, sprints, open decisions), is in
`docs/experience-platform.md`; build it inside this modular monolith (new modules via `scripts/new-module.sh`), not as a
separate solution. The core product is a reusable **Plan**; the homepage becomes **occasion-first** (one tap, results
immediately, optional chips, no mandatory search/questionnaire). Movies and series stay as one kind of experience (Movie Night).
Done so far: accounts (Users), saving (Collections), and Sprint 1: the Experiences module with seeded editorial ideas, occasion cards
first on the homepage, `/discover/[occasion]` with optional chips, `/experiences/[id]`, saving ideas, CI. Sprint 2 is done too: `POST /api/discovery/recommend`
(deterministic `Scoring` with `matchReasons` and listed assumptions; must-haves only on known data), used by `/discover/[occasion]`
and the home row; `IPlacesProvider` exists but is not configured. Sprint 3 is done: the `Plans` module (local time + UTC instant per
item from the plan's IANA zone; DST gaps rejected; owner-only, 404 otherwise; `Plans:Limits`), "Add to plan" on idea and
title pages, `/plans` (Upcoming/Drafts/Past) and `/plans/[id]` editor, home "Your plans". Sprint 4 (in progress): sharing and
RSVP are done; **reminders + the Worker** are built (see Reminders below); the Worker runs hourly in Azure as a Container Apps
Job (`infra/worker.bicep`, added once with `scripts/azure/add-worker.sh`).
**Seeded ideas never name a venue, hours, showtime or price**; durations and cost levels are labelled estimates.

Scoutzo is a global discovery platform for movies and series. It helps users find:

- what to watch (search, recommendations, natural-language "AI" search),
- where it is streaming **in their country** (subscription / rent / buy / free, with links),
- what is coming to theatres or OTT (release calendars per country),
- when a title arrived on a service and, where reliable data exists, when it leaves,
- alerts for watchlisted titles (became available, leaving soon, released).

**Initial market:** US and India. Content focus: English plus Telugu, Hindi, Tamil, Malayalam and Korean.
Regional accuracy is the differentiator: availability in India does not imply availability in the US.

**Monetization (later):** affiliate links, display ads, labeled sponsored placements, premium membership,
newsletter sponsorships.

## 2. Data rules (non-negotiable)

1. **Never let an LLM invent** streaming providers, release dates or availability. These come only from licensed data feeds.
2. Availability is always **title × provider × country × access type × time range**.
   Never store "one OTT provider" or "one OTT date" on a title.
3. Distinguish a **provider-published start date** from the **date we first observed** availability.
4. Distinguish a **confirmed** leaving date from a **predicted** one.
5. Keep **source** and **last-verified timestamp** on every availability and release record.
6. Data sources: TMDB (metadata, posters, release dates), Watchmode or JustWatch (streaming availability), with licences to be confirmed.
   Respect attribution and redistribution terms.

## 3. Tech stack (decided)

| Layer | Choice |
|---|---|
| Backend | ASP.NET Core 10 Web API, **modular monolith**, minimal APIs |
| Data | SQL Server 2025 (native `VECTOR` type for semantic search), EF Core 10, **one DB schema per module** |
| Background jobs | Hangfire first (Azure Functions later for heavy syncs) |
| Events between modules | In-process dispatcher + **outbox table per module**; Azure Service Bus later if modules are split out |
| Cache | Redis (later) |
| Frontend | Next.js + TypeScript + Tailwind (web first, React Native / Expo later) |
| LLM | Claude via the official Anthropic C# SDK (`Anthropic` NuGet), structured outputs, Batch API for bulk tagging |
| Embeddings | Voyage AI (or Azure OpenAI embeddings), stored in SQL Server |
| Observability | OpenTelemetry → Application Insights; log tokens/cost per LLM call |
| Hosting | **Azure Container Apps** (Central India): web public, API internal; Azure SQL serverless; Key Vault; ACR; GitHub Actions deploy with OIDC (see `docs/deployment.md`) |
| Tests | xUnit, architecture tests, Testcontainers (SQL Server) for integration tests |

## 4. Architecture

```
src/
├── BuildingBlocks/
│   ├── Scoutzo.SharedKernel      tiny shared types (IIntegrationEvent, PagedResult). No dependencies.
│   └── Scoutzo.BuildingBlocks    plumbing: IModule system; later outbox, persistence helpers, admin auth
├── Host/
│   └── Scoutzo.Api               wires modules together. NO business logic here.
└── Modules/<Name>/
    ├── Scoutzo.Modules.<Name>.Contracts   PUBLIC: interfaces, DTOs, integration events for other modules
    └── Scoutzo.Modules.<Name>             PRIVATE: Endpoints/ Managers/ BusinessObjects/ DataObjects/ Repositories/ ExternalServices/
tests/
├── Scoutzo.ArchitectureTests     enforces the rules below
└── Scoutzo.Api.Tests             WebApplicationFactory integration tests, one per endpoint
scripts/
└── new-module.sh                    creates a module from the template and registers it
web/                                 Next.js frontend (see "Frontend" below)
```

### Modules

| Module | Name (= DB schema, URL segment) | Responsibility |
|---|---|---|
| Catalog | `catalog` | Titles of every content kind, external ids, taxonomy terms (genres, moods, AI tags) |
| Availability | `availability` | Title × provider × country × access type over time, with change history |
| Releases | `releases` | Theatrical and OTT release events per country; calendars |
| Ingestion | `ingestion` | Adapters for TMDB, Watchmode, ...; writes to other modules only via their Contracts |
| Enrichment | `enrichment` | AI tagging and embeddings |
| Discovery | `discovery` | Recommendations (occasion → ranked ideas with reasons); later search and natural-language search |
| Users | `users` | Profiles, preferences, markets, owned streaming services |
| Collections | `collections` | Saved items in named collections (default Watchlist) for titles and experiences |
| Plans | `plans` | Plans with ordered items (ideas, titles, custom), local times + UTC instants, budget, status |
| Experiences | `experiences` | Things to do (editorial ideas now; places/events from licensed providers later) tagged by occasion, category and who they suit; the occasion list |
| Notifications | `notifications` | Alert rules and delivery |
| Context | `context` | Regional holidays, long weekends, seasonal campaigns; the V3 feature flags |
| Travel | `travel` | Destination catalogue (spatial), trip discovery from a starting city |
| Analytics | `analytics` | Anonymous usage counts: funnel steps and outbound clicks (in memory + one log line each; no database) |

Planned via `scripts/new-module.sh` (see `docs/experience-platform.md` §4): sharing/invites inside `Plans` first, then `Concierge` (conversational assistant), `Monetization`.
A second host, `src/Host/Scoutzo.Worker`, runs the modules' `IScheduledJob`s (BuildingBlocks `Jobs/`: `JobRunner` runs
each job in its own scope; `--once` runs them once and exits, for a scheduled Azure Container Apps Job; otherwise every
`Worker:IntervalMinutes`). It registers the same modules as the API (both `Program.cs` files have the module markers;
`new-module.sh` updates both), never maps endpoints and never applies migrations (the API does).

**Reminders** (Plans module; spec v4 §8, AT-11): opt-in per scheduled plan by its owner (`GET|PUT /api/plans/{id}/reminders`,
`leadMinutes` 1440 = the day before, 120 = 2 hours before; turning one on needs a scheduled, dated plan and a **confirmed**
email via Users' `IUserContacts`). `plans.PlanReminders` stores the choice and its delivery state, never a due time: the
Worker's `PlanRemindersJob` → `RemindersManager.SendDueAsync` works out each plan's start every run (first timed step, else
the plan's start time, else 9 am on its date), so editing the plan moves reminders and cancelling it (or back to draft)
suppresses them. Each delivery is recorded per plan start (`SentForStartUtc`): never twice for the same start, again after
a reschedule; when two are due at once only the closer one goes out. Rows are claimed with a lease
(`ExecuteUpdate … WHERE LeaseUntil < now`), failures retry after 5 min / 30 min / 2 h and stop after `Reminders:MaxAttempts`
(4: `GaveUpForStartUtc`, dead-lettered). Sent up to `Reminders:SendAheadMinutes` (60) early to match an hourly run. Email via
`IEmailSender` (subject "Tomorrow: Date night at 7 pm", the steps, "Open your plan" → `App:PublicUrl/plans/{id}`). At least
once: a crash between sending and recording can repeat one email. Guests don't get reminders (no guest emails are stored).
Web: `PlanReminders` (plan page side panel for scheduled plans, and the schedule dialog's Scheduled ✓ step).
**Keeping the database asleep** (Azure SQL free offer): with `Reminders:WakeupBlobUri` set, the Worker first reads a
**wake-up note** (`ExternalServices/WakeupNote`, a JSON blob `{checkAfter, lastCheck}` read with the apps' managed
identity) and returns without touching the database while `checkAfter` is ahead and the last full check is under
`Reminders:FullCheckHours` (24) old; after a check it writes the next time anything can be due, conditionally on the
blob's ETag. The API's `ReminderNudge` sets `checkAfter = now` when reminders are turned on or a plan with reminders is
saved, so changes are never missed; the nudge wins over a Worker write made in between. Unset (local, tests): the Worker
checks the database every run.

### Rules (enforced by tests/Scoutzo.ArchitectureTests; the build must stay green)

1. A module may reference another module's **Contracts** project, **never** its implementation project.
2. Contracts projects depend only on SharedKernel and other Contracts. No EF Core, no ASP.NET, no logic.
3. Each module has exactly one `IModule` class; its `Name` is the lowercase module name.
4. Every module is referenced and registered by the host (`Program.cs`, between `// <modules>` markers).
5. A module owns its tables (its own schema). It never queries another module's tables.
6. Cross-module communication: call an interface from the other module's Contracts (queries/commands),
   or publish/handle an `IIntegrationEvent` declared in the publisher's Contracts.
7. **Layers inside a module** (`docs/architecture.md`, enforced by `LayerTests`): Endpoints (HTTP only) → Managers (business
   logic) → Repositories (the only database code; return business objects) / ExternalServices (outside APIs). BusinessObjects
   are shared records; DataObjects (EF rows) never leave Repositories. Contract implementations are managers. One exception:
   Users managers use ASP.NET Identity's `ScoutzoUser` (Identity is the account store).
8. **The API speaks DTOs only** (`ApiShapeTests`, `LayerTests.Dtos_never_expose_business_objects`): request/response records live
   in `Endpoints/Dtos` (`…Dto`; the OpenAPI schema names drop the suffix, so the web's generated types keep their names), with
   explicit `ToDto`/`ToModel` mappings in `Endpoints/Mappings`. Business objects are never serialized. Data access is EF Core
   LINQ in repositories only: no SQL strings, no stored procedures (see `docs/architecture.md` → Data access).
9. **Contracts are remote-ready** (`ContractTests`): async methods only, no properties, records/enums/constants for data,
   so any module can later become its own service behind the same interface.

### Frontend (`web/`)

- Next.js 16 (App Router) with **Cache Components and Partial Prefetching on**, TypeScript strict, Tailwind v4.
  This Next.js version differs from older training data: read `web/AGENTS.md` and the bundled docs in
  `web/node_modules/next/dist/docs/` before changing framework-level code.
- **API types are generated**, never hand-written: `npm run gen:api` (API running) writes `src/lib/api/schema.d.ts`
  from `/openapi/v1.json`. Commit the generated file so builds don't need the API. If a contract changes, regenerate,
  and let the type errors show what to fix.
- All API calls happen **on the server** (`src/lib/api/*`, marked `server-only`), cached with `"use cache"` + `cacheLife`.
  `SCOUTZO_API_URL` (default `http://localhost:5080`) configures the base URL; see `web/.env.example`.
- Request-time data (`searchParams`, `params`) is read **inside `<Suspense>`**, so every route keeps a static shell
  and `next build` never needs the API.
- **Data rules apply to the UI too:** never show invented availability, providers or dates. Features whose
  backend module isn't built yet render a `ComingSoon` placeholder.
- **Viewer location** (`src/lib/location.ts`): a `scoutzo-location` cookie (country, state, city, language; never coordinates),
  set from the header's 📍 picker (browser GPS → BigDataCloud client-side reverse geocoding, or a manual choice), and once per
  browser session by `AutoLocate` (header, so whichever page comes first): it shows the browser's location popup while the location
  is a guess, refreshes a GPS location silently if still permitted, and never asks after a manual choice or a block; otherwise
  guessed from `Accept-Language`, then the first market. The state picks the language shown first (`src/lib/region-language.ts`:
  Telangana/AP → Telugu, Tamil Nadu → Tamil, Kerala → Malayalam, rest of India → Hindi, US → English). Rows put that language
  first. "Now in theatres" / "Coming soon" use real per-country release dates; nothing is labelled "trending near you"
  because no per-location trending data exists.
- **Home vs Movies** (owner's decisions, 2026-11-20/21): Home answers "what should I do now?", top to bottom:
  1. **Welcome** (accent panel): greeting, local time and city, "Make your free time count.", and the seven occasions as
     one-tap tiles (`OccasionGrid`: 4 per row on phones, 7 from sm up). Without a city, one "Choose your city" action
     (`ChooseCityButton`, opens the header's location picker via the `scoutzo:open-location` event).
  2. **Next up** strip (signed in): the next upcoming plan, or a draft to finish.
  3. **Ideas for your morning/afternoon/evening/night** (`HomeIdeas`, UX plan phase 1): three complete ideas with two facts
     (duration, cost estimate) and one action. The first is the two-stop idea for the hour (brunch / activity + food /
     dinner + a movie / dessert + a walk), planned with real places via `POST /api/discovery/combination` (one search pair,
     tab-cached); "Planned near you" only when places were found. The other two come from `recommend` (weekend on Sat/Sun,
     otherwise tonight) and cost no provider calls. Phones: a sideways row; sm+: three columns.
  4. (Quick actions and occasion chips were removed in phase 1: the header nav and the occasion grid cover them.)
  5. **Food and things to do** (`HomePlaces`): two side-by-side panels, each one featured place and three one-line places
     (`PlaceCard` variants `featured` / `row`, same details dialog), "See all" to `/restaurants` / `/activities`. One search
     each via `POST /api/discovery/home-places` (`HomePlacesManager`: local hour, then recent searches and preferences when
     signed in; the reasons are shown), fetched only when scrolled into view.
  6. **What to watch** (`WatchTabs`): one row with In theatres / New on OTT tabs (real per-country release dates), 12 each.
  7. Saved for later (signed in), 8 items.
  Pages are up to 1536px wide (`max-w-screen-2xl`); photos keep a capped height. Chips and filter buttons are 36px tall (`h-9`), occasion tiles 72px; card summaries use 16px text. **Movie truthfulness** (phase 2a): cinema rows say "New in cinemas" (release dates, not showtimes); title pages show
  "Not yet rated" for zero votes, "Expected" for future dates, hide empty tag boxes, and lead with one status action (a
  showtimes web search for a cinema release in the last 42 days, "Expected …" for upcoming, else Where to watch). /movies has 8
  sections (featured, new in cinemas, coming soon, popular and new in your language, recent movies and new series in other
  languages, an Explore line of genre/language shortcuts). **Occasion pages** (phase 2b, `configs` in `/discover/[occasion]`): each occasion offers only relevant filters (Date Night
  defaults to couples with "Budget for two"; Stay In is always at home; Vacation has Trip (day out / getaway) instead of hours;
  Movie Night's Where reads At home / Cinema); Weekend groups ideas into quick plans / make a day of it / getaways; Surprise Me
  shows one pick with "Try another" (`?pick=`); lists show 8 then "Show N more" (`ShowMoreList`, no new request).
  Restaurants/Activities show 12 then Show more, sortable by Best match / Nearest / Top rated on the loaded results.
  `/releases` groups titles by week (This week, Last week, Next week, ranges), viewer's language first within a week, ~24
  titles then Show more. **Spec layouts** (V2 master specification figures, `~/Downloads/Scoutzo_V2_Master_Specification-2.docx`): Home has 3 occasion
  tiles per row + More on phones, "Top ideas for you" (2 on phones), and New on streaming / Recent cinema releases as two
  panels (`PosterPanel`), then a full-width Coming to streaming panel (next 60 days, soonest first, "Dates may change";
  also a row on /movies' For you and Streaming tabs; hidden when the country has none). Occasion pages: occasion tabs, a "Make this … count" headline, For you + a few occasion quick chips
  (Date Night moods are editorial groupings of categories) + Filters, Top picks (4 compact cards), then Weekend collections
  (Day trips, Weekend getaways, More activities; `?group=`) or More ideas. /movies has tabs For you / Movies / TV / Theatres /
  Streaming and a compact featured carousel (≤320px). Title pages: compact backdrop, Share, "Make a plan around it", Similar
  titles (same genre, same language first). Restaurants/Activities: headline + "what" search, 5 shortcut tiles + More, a
  visible filter row, 4-column grid, collections (each one typed search). My plans: tabs Upcoming / Drafts / Past / Saved;
  a plan shows the gap between steps, Directions (map search), and a sticky summary with Add to calendar (.ics, built by the API); Share and
  Reminders are marked "soon". Not built (need data or Sprint 4): theatre comparison and movie-first experience pages,
  maps, events, Free/Indoor/Outdoor filters, plan sharing and reminders. **Where to watch** (phase 2c): Availability is fed by TMDB's watch providers (powered by JustWatch; credit it) through
  Ingestion's `IWatchProviderFeed` and Catalog's `GetExternalIdAsync`. With a database, `availability.Offers` keeps each
  title × country × provider × access type with first observed / last verified / removed, and `availability.Checks` the last
  fetch: a title is re-fetched at most every 24 h when its page asks. Offers already there at the first check have no start
  date (never shown as "new"); later arrivals get "first seen" dates and feed `/new-and-leaving`. Departures aren't
  announced, so "Leaving" is always empty. Without a database offers are shown live, without history. No sample data.
  Title pages: an ⓘ next to the rating opens the details (release, language, runtime, status, tagline, budget, box office,
  US/IN age ratings, IMDb/TMDB links); the viewer's age rating shows as a chip; key crew sit under the synopsis; "Where to
  watch" shows provider logo icons per Stream / Free / With ads / Rent / Buy (no prices: the free feed has none); a Release &
  streaming timeline merges TMDB release dates with services; "Top billed cast" (photos link to TMDB). Cast (15), key crew,
  budget, revenue and age ratings come from the TMDB import (`credits`, `content_ratings`) into the item's attributes JSON;
  existing titles need a re-import to get them. **Plans are events** (`/plans/[id]`): a header card (cover from the first idea, title edited in place, date + start/end time,
  area, guests by name with + Invite, Share, Add to calendar, ⋯ for status/delete; "Edit date, time & place" opens the details
  form), then the Itinerary timeline: each step shows time, title, its place (📍 name · Directions ↗ · Change · Remove, or "📍 Add
  a place", which searches places pre-filled from the step title near the event's area) and ✎ to edit time, cost and notes.
  "+ Add to itinerary" offers Restaurants, Activities (Google, as on those pages), Movies (search, recent cinema, new on
  streaming), Ideas (the occasion's) and Your own. A step's place is stored as the provider's place id + its name only
  (`PlaceId`, `PlaceName`); the map link is built from them. "Add to plan" on a place asks where it goes: as the place of an
  existing step, or as a new step; a place-only step can be folded into another step (`use-as-place`). Plans carry
  `StartTime`, `EndTime`, `Area` and guest names (`GuestsJson`, up to 20, no accounts or contacts). Sharing (v2): `POST
  /api/plans/{id}/share` `{expiry: 7d|30d|never, showCosts}` returns a 256-bit token once (only its hash is stored in
  `plans.PlanShares`); friends open `/p/{token}` (no sign-in, no-store/noindex/no-referrer; notes never shared; costs and
  budget only when shown) and can "Make this plan mine" (`/plans/new?from=`); `DELETE …/share` revokes. **RSVP:** each guest name is an invitation with a personal link (`/i/{token}`, hash stored, no account): Going / Maybe / Can't, name, extras (organizer's max, optional approval), private note, deadline; capacity is never overbooked (answers save against `PlanRsvpSettings`' version); the plan page has "Guests & RSVP"; public share links show only counts. Each place step stores our kind label (`PlaceKind`: restaurant | activity | getaway; guessed from the provider's type for
  older steps). Plan views (own and shared) add per place live provider facts (type such as "South Indian restaurant", rating,
  price level, location, open now) via `IPlacesProvider.GetPlaceAsync` (search-tier fields; cached 10 min in memory; never
  stored), the distance from the previous place, Directions (turn-by-turn `maps/dir` to the place id), the plan's total time
  (event start–end, else first to last timed step) and a whole-route link through every place. The web shows kind badges,
  "N km from you" when the viewer's browser already allows location (never sent), otherwise from the previous stop. My plans: "+ New plan" opens the **Plan Builder** `/plans/new` (spec v4, notes in `docs/plan-builder-implementation.md`: preferences, Add to plan categories, itinerary with placeholders and Choose →, sticky summary; the draft lives on this device until saved; signed out, saving asks to sign in and keeps the draft; `/plans?new=1` redirects there; `/plans/{id}/edit` edits a saved plan the same way, saved with `PUT /api/plans/{id}` + `If-Match` (412 when changed elsewhere); creating with `clientDraftId` is idempotent, which makes the import after sign-in safe; steps keep a `StepKind`; **templates** (`lib/plan-templates.ts`: Date night / Friends' day out / Stay in plus multi-step ideas) add placeholders after the steps or replace them, with Undo; **estimates**: each step has a duration and a cost for the group or per person (`CostBasis`, `Quantity`; group cost derived, so it follows the party size); the summary shows total vs activity time and flags a step that starts before the previous one ends, with a one-tap fix; **scheduling** is its own confirmed step: `POST …/validate` (errors / warnings with keys / ambiguous DST times, also in plan details) and `POST …/schedule` with If-Match, acknowledged warning keys and DST choices (422 + current validation otherwise), through `PlanScheduleDialog` from the ⋯ menu and the builder's Save & schedule; **calendar export** is built by the API (`GET …/calendar`, shared `GET /api/shared/plans/{token}/calendar` without notes or internal ids; real lengths only), downloaded via Next `/plans/{id}/calendar` and `/p/{token}/calendar`; the builder's pickers page movie search (Show more) and show ideas/saved/places 12 or 10 at a time) and
  event cards (date badge, time · place, You + N, steps, status). **Section states:** each places section shows "couldn't be loaded"
  with Retry (`LoadError`; Retry is a fresh request, never the cached failure); "no location" asks for one instead. Sections carry no description line: a short highlighted tag beside the title (`SectionTag`: "For you",
  "Top rated", "Telugu first"; Home places get `tag` from the API, "Top rated" sorting the best rated nearby first) with the longer
  why as its tooltip. Filters take one line: places pages share `PlaceToolbar` (area · Near me · a Filters menu, then one
  scrolling row of cuisines/kinds); /movies has one row of Genre/Language/Type/Year menus; occasion pages (`/discover/[occasion]`) have a Filters
  menu (`FilterMenu`: where, with, budget, time) beside one scrolling row of interests, and their small print sits behind an ⓘ;
  `/releases` puts channel, window, country and languages on one scrolling line. Sections are 16px apart on phones and 24px on larger screens (`flex flex-col gap-4 sm:gap-6`). Local time comes from the
  browser's IANA zone (`scoutzo-tz` cookie, `src/lib/local-time.ts`), otherwise a labelled per-country guess. All other movie content, and the Genre/Language/Type/Year filter menus (`CategoryMenus`), live on `/movies`; the header has logo, **Movies / Restaurants / Activities / My plans** (Restaurants and Activities in the ☰ menu on phones, My plans from lg up), location, search and the ☰ menu.
  **Header search** (`HeaderSearch`) covers movies, restaurants and activities: the empty box cycles "Search movies… /
  restaurants… / activities…"; while typing, a menu offers the three with the likeliest first (food words → Restaurants,
  things to do → Activities, else Movies; Enter picks it). Movies go to `/browse?q=`; places to `/restaurants?q=` or
  `/activities?q=`, which use a cuisine or kind when the words name one, otherwise search Google with the typed text
  (`query` on `POST /api/discovery/places/browse`, max 60 characters, one search per query, browser-cached).
  `/releases?channel=ott|theatrical` shows one channel per page. Anything reading the clock awaits `connection()` first.
- **Nearby places** (idea pages): Google Places API (New) Text Search through `IPlacesProvider` (Ingestion,
  `ExternalServices/GooglePlaces`, answered to other modules by `Managers/PlacesManager`), called by `POST /api/discovery/places` (Discovery; rate limited `RateLimitPolicies.Places`).
  Each idea has an editorial `PlaceSearch` phrase (Experiences seed); at-home/far-away ideas have none. Key: user-secrets
  `GooglePlaces:ApiKey`; without it the adapter returns nothing and the UI says so. The viewer's position is sent only per
  request (POST body, never URLs/logs), rounded to 3 decimals, never stored. Show only provider-reported facts (no invented
  specials/offers), credit review authors, link every place to Google Maps, show "Results from Google Maps", and don't store
  Google content (only place ids may be kept, per Google's terms).
  **Cost rules (keep them):** Google bills each request at the tier of the most expensive field in its field mask. Searches use
  `SearchFieldMask` (Enterprise tier: rating, price, hours, website, photos; never reviews/summary/amenities). The Atmosphere
  fields come only from `GetExtrasAsync` (Place Details) when the viewer opens "More". Searches for a clear kind of place (park, museum, bowling alley, cinema, …; `GooglePlacesClient.IncludedTypes`)
  keep only that Google place type (no offices called "… Park"); around a point, results more than 3× the radius (min 25 km) away are dropped (`WithinReach`); only when none is near does one plain search follow. Home's
  featured place is the first one with a photo. Filters run in the browser on the loaded
  results (no new calls). Combinations make one search per step (anchor + one partner search around all anchors), not one per
  option. The web keeps results in browser memory for 10 minutes per area/position (never on our servers). Photos load lazily.
  Idea pages are places-first (compact header, area search, filters: open now / rating / price / distance).
  **Restaurants and Activities pages** (`/restaurants`, `/activities`, `PlacesBrowser`): `POST /api/discovery/places/browse`
  (`BrowsePlacesManager`; one search per category + kind + area/position) with `GET /api/discovery/places/kinds` (cuisines from
  the Experiences vocabulary; activity kinds from `ActivityKinds`, shared with Home's "Things to do", each with the hours it
  suits). Restaurants take an optional cuisine (saved cuisines first); Activities start with a kind that suits the local hour.
  Same filters, tab cache, position and Google rules as idea pages; cuisine and area searches are remembered when signed in.
  **Cuisines:** ideas whose place search (or a combination step) names a restaurant offer a cuisine picker ("Any", the viewer's
  saved cuisines as chips, the rest in a menu). `cuisine` on `/places` and `/combination` puts the cuisine's search term before
  "restaurant" (`CuisineSearch`: "rooftop restaurant" → "rooftop South Indian restaurant"); other searches are unchanged. Each
  cuisine is one new search when picked (browser-cached like the rest), never several at once. Place photos go
  through `/place-photo` (Next route) → `GET /api/discovery/places/photo` → Google's short-lived URL, so the key stays server-side;
  photographers are credited on the image. Combination ideas (Experiences `Steps`, e.g. dinner + movie) use
  `POST /api/discovery/combination`: the longest step anchors (the cinema), the best-rated nearby place for each other step is
  found around it, and a suggested timeline is built. Travel times are estimates from distance (labelled); showtimes are not
  known (no licensed feed), so the movie step says "pick a show around …" and links to the cinema. "Add this evening to a plan"
  saves it as a timed plan. Below the pairings, combination idea pages list every stop's places at once, side by side on wide screens (stacked on phones)
  ("1. Market · Farmers markets", "2. Brunch · Brunch restaurants", 6 shown, "Show all" for the rest): `step` (0-based) on
  `POST /api/discovery/places` searches that step's phrase; one search per stop (browser-cached).
- **Live data** (events, showtimes, booking links, ticket prices; spec *Live data, showtimes & ticket booking* v1.1, notes and
  provider findings in `docs/provider-integration-implementation.md`): Ingestion's regional registry (`ILiveDataCoverage`,
  `Managers/LiveDataRegistry`) uses an `ILiveDataSource` adapter only when it is configured, licensed for the country
  (`LiveData:Providers:{id}:Countries`, `Priority`) and flagged on (`FeatureManagement:LiveData.{id}`, Microsoft.FeatureManagement);
  `GET /api/discovery/live-data?country=` reports each capability. **MovieGlu** (`ExternalServices/MovieGlu`; showtimes +
  booking links; keys `MovieGlu:Client`, `MovieGlu:Territories:{US|IN|XX}:ApiKey|Authorization` in user-secrets; the
  sandbox (`MovieGlu:Sandbox`, on in development) answers with labelled test data; production flag off) answers
  `IShowtimeProvider`: films matched by IMDb id first, cached 1 h / 30 min in memory (quota), no ticket prices (the feed
  has none), booking links resolved per click as https. Discovery's `POST /api/discovery/showtimes` and
  `…/showtimes/booking-link` serve title pages of movies in cinemas in any market (theatrical release in the last 42 days;
  Indian films often lack a US date; `?showtimes=1` for any movie; films missing from MovieGlu's top-25 "now showing" are
  found with its title search): `ShowtimesPanel` (date strip, cinemas by format, Book on … / Add to plan as a timed step at the cinema)
  where a provider covers the country, otherwise **Cinemas near you** (`CinemasNearby`: Google cinemas, no times).
  **"In cinemas" is combined by availability** (Home's cinema panel, /movies' cinema row): `POST /api/discovery/now-showing`
  (MovieGlu's now-showing list for the viewer's city, matched by IMDb id, missing films imported from TMDB, 3 per request;
  web `getNowShowing`, cached an hour per country + city) comes first as "Near you", then TMDB's recent release dates
  (`combineInCinemas`); city search points are cached a day (`CityPoints`).
- **Idea and occasion photos** come from Unsplash via its official API (`scripts/photos/fetch-photos.mjs`: `search` builds a
  contact sheet, a human/agent picks in `scripts/photos/choices.json`, `apply` records credits in `web/src/lib/photo-credits.json`
  and sends the required download pings). Follow Unsplash's API guidelines: hotlink `images.unsplash.com` (sized by the image
  loader; never re-host), credit photographer + Unsplash with `utm_source=scoutzo&utm_medium=referral` links (idea page, footer),
  skip Unsplash+ photos. Key: user-secrets `Unsplash:AccessKey`. Demo keys allow 50 requests/hour.
- **Theme and motion** (owner's decision, 2026-11-30): light and colourful by default (violet accent, tinted surfaces,
  `--tint-N`/`--ink-N` colour pairs, tokens in `globals.css`); Dark and System stay in the ☰ menu. Subtle motion is
  global CSS and must stay off under `prefers-reduced-motion`. Use the tokens, never hard-coded colours.
  Depth and colour are global too (`globals.css`): soft shadows on panels and cards, gradient primary buttons, a drifting
  colour wash behind the page, the home `.hero` panel, `.text-gradient` page headlines (large text only), chips tinted
  in turn, cards that rise in on scroll. Scroll effects move, never fade: text must keep its contrast (axe checks it).
- **Images**: the database stores only TMDB image paths (never image files). `next/image` uses a custom loader
  (`src/lib/tmdb-image-loader.ts`) that points each srcset entry at the nearest TMDB size on `image.tmdb.org`,
  so the Next.js server does not re-encode them. Stub paths (`/stub/...`) and missing posters render a generated tile.
  The footer carries the TMDB attribution that TMDB's terms require; commercial use needs a TMDB commercial licence.

### Extensibility decisions

- **Content kinds are data**, not an enum (`catalog.ContentKinds` rows: movie, series; later anime, documentary, ...).
  Kind-specific fields go in a JSON `Attributes` column.
- **Taxonomy is data**: `Vocabularies` (genre, mood, pacing, theme, tone, audience) and `TaxonomyTerms`.
  Term assignments record their `Source` (Provider / Ai / Editor) and `Confidence`.
  A provider re-import replaces only that provider's terms and never wipes AI or editor tags.
- **External ids** live in their own table as (Source, Value), e.g. ("tmdb", "movie:603") and ("imdb", "tt0133093"),
  so new providers need no schema change.
- **Providers sit behind adapter interfaces** in Ingestion (one folder per provider).
- **Markets** (US, IN) and their languages are configuration first, and a reference-data module later.
- New features ship behind feature flags (Microsoft.FeatureManagement) when they are added.

## 5. AI design (for layer 3)

Use deterministic pipelines with bounded LLM calls. Do not build autonomous agents except the concierge.

| Capability | What it is | Model guidance |
|---|---|---|
| Categorization | Batch job: synopsis + metadata → tags from the fixed taxonomy (structured output); store results, never re-tag unchanged titles | Claude Opus 5.5 (`claude-opus-5-5`); evaluate Haiku 5.5 (`claude-haiku-5-5`) on a sample; use the Batch API |
| NL search | One call: user text → validated `SearchFilters` JSON; then SQL + vector search + **verified** availability; ask a clarifying question when ambiguous | Opus 5.5, or Sonnet 5.5 (`claude-sonnet-5-5`) if latency matters |
| Recommendations | Mostly code: filters + vector similarity + preference scoring; an LLM only writes the short explanation | |
| Release monitoring | Pure code: diff feed snapshots, write history, emit events. No LLM. | |
| Concierge (later) | Tool-use agent whose tools read only our verified DB | Opus 5.5 |

Keep an eval set of about 50 real queries with expected filters, and re-run it on every prompt or model change.

## 6. How we work

- **Build in layers, and stop for human review after each one.** Do not build the whole app in one go.
  1. **Structure**: ✅ done (commit "Layer 1: modular monolith structure").
  2. **Bare-bones APIs**: 🟡 partly done: Markets, Catalog, Availability (spec below). The other modules' stubs are paused.
  3. **Real implementation**: module by module. 🟡 Catalog (SQL Server, EF Core) + Ingestion (TMDB) + Releases (per-country
     theatrical/digital dates from TMDB) in progress, started early at the owner's request. Without a connection string the
     Catalog falls back to its in-memory sample data and Releases returns empty results (it never invents dates).
- Keep changes small and focused, and run `dotnet build` and `dotnet test` before finishing.
- Warnings are errors (`TreatWarningsAsErrors`). Nullable is enabled.
- NuGet versions live only in `Directory.Packages.props` (central package management). Never put a version in a `.csproj`.
- Create new modules only with `scripts/new-module.sh <PascalName> "<purpose>"` (run it from Git Bash on Windows).
- Secrets (TMDB token, Anthropic key, connection strings) go in user-secrets or environment variables, never in git.
- **Settings** (`BuildingBlocks/Settings/ScoutzoSettings`):
  - **Where:** `config/appsettings.json` holds the settings the API and Worker share, with production's values;
    `config/appsettings.{Development|Staging|Production}.json` only what differs (Staging = UAT; it matches production
    for now, so it's empty). Both hosts copy `config/` next to the app as `shared/` and load it before their own
    `appsettings*.json`, which hold only what that host alone needs (API: CORS, migrations on; Worker: migrations off).
  - **Checked:** bind options with `services.AddSettings<T>(configuration, T.Section)`: unknown keys are errors, data
    annotations (`[Required]`, `[Range]`, …) run when the app starts (it won't start with a bad setting). Mark secrets
    `[Secret]`.
  - **Build checks** (`SettingsTests`): each host starts in each environment from the files alone; no file holds a
    secret; every section in a file is one the code reads; host files don't repeat shared settings; every secret is
    passed on by `infra/main.bicep` and `infra/worker.bicep` (or listed with why that host doesn't need it); every country
    MovieGlu is on for in production has its keys in the template.
- **Auth & security** (do not weaken): ASP.NET Core Identity with the HTTP-only, SameSite=Lax `scoutzo.auth` cookie;
  personal endpoints use `.RequireAuthorization()` and `ICurrentUser.RequiredUserId`, and every query filters by that
  user id (another user's data is a 404). Every state-changing `/api` request needs header `X-Scoutzo-Csrf: 1`
  (`CsrfHeaderMiddleware`). Auth endpoints are rate limited (`RateLimitPolicies.Auth`). The browser talks only to the
  Next.js app, which forwards the cookie server-side (`web/src/lib/api/session.ts`); personal data is never put in
  `"use cache"`. Per-user limits (e.g. `Collections:Limits`) are the hook for a future paid tier.
- **Sign-up** asks for first name, last name, email, password and confirm password, all required. Rules live in
  `web/src/lib/register-validation.ts` (the form checks on blur/submit, the server action re-checks) and again in the API
  (`Register`: names 1–50 characters, one plain email address with a dotted domain). **Passwords** (owner's rule, 2026-11-21):
  at least 8 characters with an uppercase letter, a number and a special character, enforced by Identity options (plain messages
  from `ScoutzoIdentityErrors`); the sign-up and reset forms show a strength bar and live checklist (`web/src/lib/password-rules.ts`). The display name
  starts as the first name. Older accounts have no first/last name (nullable).
- **Preferences** (Users module, `users.Preferences`, one row per user, code lists as JSON): interests (the Experiences
  categories: kinds of places and things to do), cuisines (editorial list in `PreferenceOptions`), movie genres (catalog genre
  codes) and movie languages (market languages); all optional, with per-group limits. `GET /api/users/preferences/options`
  (public), `GET|PUT /api/users/me/preferences`. After sign-up the web sends people to `/welcome` (a skippable pass at the
  same form), then on to where they were going; `/preferences` edits them any time. Used today: Discovery takes saved
  interests as the default when a search picks none (`IUserPreferencesQueries`, and says so in `assumptions`); `/movies`
  and the home movie rows put preferred languages first, and `/movies` leads with preferred genres
  (`withPreferredLanguages` / `withPreferredGenres`; only codes reach the cached queries, never the user). Cuisines (the
  list lives in the Experiences vocabulary, with a search term each) narrow restaurant searches on idea pages: see Nearby places.
- **Recent searches** (Users, `users.SearchHistory`; `IRecentSearches` contract): the newest 20 per signed-in user, one per
  kind and value: `cuisine` and `area` (recorded by Discovery's `SearchMemory` on place searches), `idea` (idea page opened) and
  `movie` (header search), the last two posted by the web (`rememberSearch`). Never kept signed out. Listed with delete and
  "Clear all" on `/preferences`; `GET|POST|DELETE /api/users/me/recent-searches`. Home's rows use those from the last 14 days.
- **Email** (transactional only, never marketing): `IEmailSender` in Notifications.Contracts; Notifications renders Scoutzo's
  layout (`EmailTemplate`, all caller text HTML-encoded) and sends through ZeptoMail (`ExternalServices/ZeptoMail`, global data
  centre `api.zeptomail.com`, from `noreply@scoutzo.app`, open/click tracking off, no automatic retries). Key: user-secrets /
  Key Vault `ZeptoMail:ApiKey`; without it (or with the `not-configured` placeholder) emails are logged as skipped. Logs never
  contain recipient addresses or links (they carry one-time tokens). Account emails live in Users (`AccountEmails`):
  sign-up sends a confirmation link (3 days); `POST /api/auth/forgot-password` always answers 202 (no account enumeration)
  and sends a reset link (2 hours, single use; also confirms the email and clears lockout). **Option A** (owner's decision,
  2026-11-21): accounts work before the email is confirmed; a banner and the account page offer "Resend". Each kind of
  email goes to an account at most once a minute. Links use `App:PublicUrl` (`https://scoutzo.app`; dev
  `http://localhost:3000`) → web pages `/verify-email`, `/reset-password`, `/forgot-password`. Tests use `FakeEmailSender`.
- **Dynamic experience engine** (spec *Dynamic Experience Discovery & AI Intelligence Engine* v1.0; record and decisions in
  `docs/experience-engine-implementation.md`; current look kept).
  - **Step 1:** Experiences holds versioned **templates** (`ExperienceTemplates` + steps / occasions / rules, seeded by
    migration, served from memory; `IExperienceTemplates`, `GET /api/experiences/templates?occasion=`).
  - **Planning context:** Discovery resolves it with `POST /api/discovery/context` (city id and centre via
    `IPlacesProvider.FindCityAsync`, cached a day; zone from browser > US state > country; currency and distance unit).
  - **Rule:** generations are not written to SQL; only saves are.
  - **Step 2:** `POST /api/discovery/generate` (`ExperienceComposer`) composes up to three real plans.
    - **Inputs:** Google venues open for their whole slot (structured hours), MovieGlu screenings as anchors (dinner timed
      backwards), travel from **HERE** (`IRoutingProvider`; labelled estimate fallback) and **WeatherAPI** forecasts
      (`IWeatherProvider`; outdoor warnings).
    - **Output:** `ideaOnly` with `missing` capabilities when live data is absent.
    - **Step 3:** idea pages with a template get **Plan it for real** (`ExperiencePlanner`): preferences → candidate tabs,
      timeline and summary → "Customise & save" hands the candidate to the Plan Builder (`candidateToDraft`,
      `/plans/new?handoff=1`). Generates only on request; nothing stored server-side.
    - **Step 4:** "Change" a stop: `POST /api/discovery/replace-step` (stateless; other stops locked, never moved; the new
      venue is timed between them with HERE travel and buffers, open throughout) and `applyAlternative` + Undo on the page.
    - **Step 5:** one-tap plan links (`planLink`: `?plan=1&date=&start=&title=&people=`, auto-plans on the idea page,
      choices kept in the URL): occasion pages' "Plan it now" row (`PlanItNow`; weekend → Saturday, after 10 pm →
      tomorrow), Home idea cards, a movie's "Dinner + movie" (film pre-picked; Movie picker from now-showing), "Try tomorrow".
    - **Step 6:** one-tap rows offer only templates the country can plan (movie/event steps need a showtimes/events
      provider); saved plans are re-checked against Google's live facts (`PlaceCheck`: closed for good/for now, or not open
      for the step's time by regular hours) on the owner's plan page (`check` per step, no extra calls) and in reminder emails
      ("Heads up", no extra database wake-ups; the Worker needs `GooglePlaces__ApiKey`). Showtimes aren't re-checked yet.
      Reminder emails also carry the forecast for the plan's hours at its first place (`PlanWeather`; "Heads up" for
      likely rain or an official warning; the Worker needs `WeatherApi__ApiKey`).
    - **Step 7:** at-home movie night: films streaming in the viewer's country (Catalog `GetPopularAsync` + Availability
      `IWatchOptions`, TMDB/JustWatch), language first, optional genre or a film from its page ("Watch it at home");
      Snacks then the film for its runtime; included before rent/buy; no prices.
    - **Step 8:** streaming services you have (Users preferences, provider ids; one chip per service with its plans);
      a night in puts films on your services first and marks them "yours".
    - **Home** shows the city's weather and official warnings (`POST /api/discovery/weather`): a badge beside the city with details in a popover, and warnings highlighted under the greeting.
    - **More:** `docs/routing-weather-implementation.md`.
- **Scoutzo V3** (spec *Context-aware discovery & connected travel planning*; record and tracker in
  `docs/scoutzo-v3-implementation.md`, flags `V3.*` served by `GET /api/context/features`):
  - **Context module:** `GET /api/context/season` (holidays from Nager.Date for the US, India's fixed national holidays,
    verified extras in `Context:Holidays` with their source; long weekends; the campaign whose window, 14 days before
    to the end of the long weekend, includes today in the viewer's zone).
  - **Occasion workspaces** (`V3.Workspaces`): `/discover/[occasion]` opens on results (`OccasionWorkspace`, sections in
    `lib/workspaces.ts`, logic in `lib/workspace.ts`): picking a place re-centres the other sections; a new explore area
    re-centres everything; locks and far-pick warnings; picks kept on the device a day; "Make it a plan" → Plan Builder.
    Each places section has its own "Near … ▾" control (`SectionScope`: around the picks, the explore location or a typed
    area; a distance slider in mi/km sent as `radiusKm`, a hard limit) and "Load more" (`cursor`/`nextCursor` on
    `places/browse`: one more billed search per tap, only on that tap).
  - **Seasonal home** (`V3.SeasonalHome`): category shortcuts and the holiday banner above the welcome panel.
  - **Trips** (`V3.Trips`, off in production, on in Development): the `Travel` module (`travel.Destinations`, an editorial
    catalogue with a `geography` point per destination; EF Core + NetTopologySuite, spatial index in the migration;
    answers cached `Travel:CacheMinutes`). `POST /api/trips/discover` (`TripsManager`): from a starting city (catalogue
    match, else one cached places-provider lookup) → ranked candidates, near misses with their trade-off, one-tap widen
    suggestions; with a destination, a day-by-day outline (kinds of things only). `GET /api/trips/options|destinations`.
    **Only driving has numbers** (time from distance, fuel as a range from `Travel:Countries:*`, both labelled estimates);
    stays, food, activities, airfare and train fares are listed as "not priced yet", never zero, and nothing claims to fit
    the budget. Web: `/trips` (`TripWorkspace`, `BudgetSlider`, logic in `lib/trips.ts`): the budget is one group total
    shown per group or per person; preferences live in the URL; only the newest search's answer is shown; a
    destination's places come from `places/browse` with `city: null` (one search per tab). `/discover/vacation`
    redirects to `/trips`; the header search offers Trips. The form is a draft: a change offers **Search again** (nothing
    searches by itself); Days and People are number boxes; Leaving/Returning dates set the days. A destination shows
    **Stay and getting there** (`TripBooking`): real hotels plus dated links out to booking sites for hotels, flights
    and rental cars (`lib/trip-links.ts`). Prices appear only from the price provider below, and only when asked for.
  - **Trip prices** (2026-12-03; flag `LiveData.airscraper`, **off in production**, on in Development): flight fares and
    hotel prices from **Air Scraper** on RapidAPI (`ExternalServices/AirScraper`, Ingestion's `ITravelPriceProvider`; key
    `AirScraper:ApiKey` in user-secrets, not deployed). It reads Skyscanner's site unofficially: it is not a licence from
    Skyscanner, so production stays off until the owner decides on the source and a paid plan.
    - **Every request is billed** against a small monthly allowance (20 on the free plan), so: prices load only when the
      traveller taps "Check fares for your dates" / "Show prices for your dates" (`POST /api/trips/fares`,
      `POST /api/trips/stay-prices`); airports and places are looked up once and kept 90 days, a search's answer
      `AirScraper:CacheHours` (6), in memory and the durable cache; no retries; once the allowance is used the adapter
      answers nothing until it resets. The test host blanks the key (`ScoutzoApiFactory`): tests must never reach it.
    - **Shown as found:** fares are for one adult in economy, the cheapest five, with airline, local times, stops, the
      source and the time fetched; a hotel's nightly price is put on a Google hotel only when it is surely the same hotel
      (`matchHotelPrice` in `lib/trip-prices.ts`: within 500 m and a similar name), the rest are listed separately.
      `available: false` (no provider, allowance used, failure) shows the links out and no price. Prices are never
      estimated, converted, totalled or added to the itinerary's costs.
    - **Not from this provider:** rental car prices (its car search fails upstream), restaurants and sights (Google).
  - **Trip itinerary** (P1): `POST /api/trips/itinerary` (`ItineraryManager`, deterministic, nothing stored): the journey
    out and back (HERE route when available: `TripsManager` also routes the best `Travel:RouteTop` drives in discover),
    a stay, meals and sights with times, hops (labelled estimates), warnings and a cost breakdown. Four places searches
    per destination, kept in memory `Travel:PlacesCacheMinutes`; a place is planned only where its regular hours cover
    the slot (no hours = "unverified", said). `choices` (slot → place id: "stay", "d2-lunch") are the traveller's picks
    and locks, never moved; `avoid` are replaced places. **Costs:** fuel estimate, food from Google's published
    `priceRange` per person (search tier), everything else `notPriced` (never zero); "Known so far" is not a total.
    Web: `TripItineraryPanel` ("Suggested plan", built when a destination opens: owner's decision 2026-11-30; Replace, Lock, Change stay; logic in
    `lib/trip-itinerary.ts`); "Save as a plan" hands a multi-day draft to the Plan Builder (`itineraryToDraft`).
    **Sights:** plus one search per trip style (at most two; `TripStyles.SightSearch`), mornings to the styles and
    afternoons to general sights; tour sellers and visitor centres are never planned.
  - **Airports:** each destination names the airport to fly into (`DestinationAirportData`, an editorial choice checked
    against OurAirports; code, name, straight-line km), shown when flying and used in the flight search link; over
    250 km away is a trade-off. Never airlines, routes, times or fares.
  - **Provider health:** add `.TrackProviderHealth(id, name, isConfigured)` (before the resilience handler) to every new
    provider's typed HttpClient; `GET /api/admin/providers/health` (admin key) reports status, counts and timings per
    provider since the process started. In memory per process; never URLs, keys, queries or positions.
  - **Tests:** `npm test` (Vitest), `npm run e2e` (Playwright against running apps; screenshots in
    `docs/screenshots/v3/`).
- **Analytics** (2026-12-02; flag `Analytics.Events`, on): anonymous usage counts only.
  - **What:** `POST /api/analytics/events` takes one event from a fixed vocabulary (`UsageEvents`: funnel steps
    `idea_planned`, `trip_searched`, `trip_opened`, `plan_started`, `plan_saved`, `plan_scheduled`, `plan_shared`,
    `calendar_added`, and `outbound_click` with a `target` kind and a `provider` slug), a screen (`surface`) and the
    market. Anything else is a 400. **Never** a user, session, id, address, search text or position: don't add one.
  - **Where it goes:** counted in memory per process (`GET /api/admin/analytics/summary`, admin key) and written as one
    log line (`usage outbound_click trips hotel booking-com US`), the lasting record. **No database table on purpose:**
    a write per click would keep the serverless database awake.
  - **Web:** `UsageTracker` (layout) counts clicks on links that leave the site for the whole app: `classifyOutbound`
    (`src/lib/usage.ts`) names the kind of site and a fixed provider from the host, never the address; a link can say
    what it is with `data-out` / `data-out-provider`. Funnel steps call `track(name)` (`usage-tracker.tsx`); both go
    through the `recordUsage` server action, best effort. Nothing is counted on account, sign-in or invitation pages.
    The About page says what is counted: keep it true.
- **Traffic and the serverless database** (2026-11-23: crawler traffic used up the Azure SQL free allowance in two days):
  - **`robots.txt`** (`web/src/app/robots.ts`) allows only `/`.
  - **Rate limit:** `web/src/proxy.ts` limits each IP to 120 page or server-action requests a minute, or 20 for bots and
    scripts (`src/lib/rate-limit.ts`, in-memory per replica; prefetches, static files and images not counted), with 429 +
    Retry-After.
  - **Ideas from memory:** Experiences serves the published ideas from memory (`CachedExperienceSource`, refreshed every
    `Experiences:CacheMinutes` = 10), so listing ideas doesn't touch SQL. New per-request database reads on public pages
    should be cached the same way.
  - **Cold starts don't wake the database** (2026-12-01: the API scales to zero and was started ~80 times a day; the
    database never slept and cost about $9 a day): with `DurableCache:BlobPrefixUri` set (Azure; env var on the API),
    `IDurableCache` (BuildingBlocks `Persistence/DurableCache`: memory, then one JSON blob per key, then the source)
    answers catalog lists, a title's details, releases and where-to-watch answer, release calendars and a city's
    now-showing list (6 h / 1 h, so an import shows late by that much; "not found" is never kept:
    `GetOrCreateFoundAsync`); migrations are checked once per build (a note per module, keyed by its assembly's build id; delete the
    `worker/cache/migrated-*` blobs after restoring or resetting the database); ideas and templates are served from the
    code's seed definitions (`Experiences:FromDatabase` reads the tables); the key ring is read on first use, not at
    start (removed in `AddScoutzoModules` after every module registers: sign-in setup adds it back otherwise). Never put personal data in the durable cache. Unset (local, tests): no caching, every start checks.
  - **Scanner probes** (`isProbe` in `src/lib/rate-limit.ts`): addresses only scanners ask for (`/.env`, `/.git/…`,
    `/wp-admin/…`, `*.php`, `/api`, …) get a bare 404 before any page work. The web has no `/api`, `/admin`,
    `/config` or `/upload` routes: don't add one without changing that list.
  - **API request line** (`UseRequestLine`): one log line per API request with the route's pattern, status and time
    (`api GET /api/catalog/items/{id} 200 41 ms`), never ids, query strings or users. A request that waited tens of
    seconds is the one that woke the database.
  - **Bots** (`web/src/proxy.ts`): self-declared bots get 403 everywhere except `/`, `/about`, `/p/…` and `/i/…`; every
    page request logs one line (`visit GET /title/* person`: first path segment only, a bot's user agent, never IPs).
  - **Azure settings:** database auto-pause 15 minutes; the log workspace is capped at 0.2 GB a day; EF command logs are
    at Warning.
- The Data Protection key ring (auth cookie, email-link tokens) is stored in `users.DataProtectionKeys` when a database is
  configured, so sign-ins survive restarts, scale-to-zero and multiple replicas.
- Database tests (`tests/Scoutzo.Api.Tests/Database`) run against SQL Server in Testcontainers: Docker/OrbStack must be running.

- **Deployment:** `docs/deployment.md`. Merging to `main` → CI → `deploy.yml` builds images in ACR and rolls out
  `quest-api` then `quest-web`. Infra is `infra/main.bicep`; one-time setup `scripts/azure/provision.sh`; catalog load
  `scripts/azure/seed-catalog.sh`. Never put secrets in the repo or workflow files (Key Vault + repo *variables* only).

### Commands

```bash
dotnet build
dotnet test
dotnet run --project src/Host/Scoutzo.Api      # http://localhost:5080/health, /openapi/v1.json
dotnet run --project src/Host/Scoutzo.Worker   # background jobs every 5 min (add -- --once to run once and exit)

# Local database + real data (needs OrbStack or Docker Desktop)
scripts/dev-setup.sh                 # once: .env SA password + user-secrets (connection string, admin key)
docker compose up -d                 # SQL Server 2025 on localhost:1433; the API applies migrations on startup
scripts/import-starter-catalog.sh    # popular te/hi/ta/ml/ko/en titles from TMDB (needs Tmdb:ReadAccessToken)
dotnet ef migrations add <Name> -p src/Modules/Catalog/Scoutzo.Modules.Catalog -s src/Host/Scoutzo.Api -o Repositories/Migrations

cd web
npm install
npm run dev        # http://localhost:3000 (needs the API running)
npm run gen:api    # regenerate API types from the running API
npm run lint && npm run typecheck && npm run build
```

## 7. Layer 2 spec: bare-bones APIs

Goal: every MVP endpoint exists with its **final request/response contract** and returns **stub data**,
so the API shape can be reviewed in OpenAPI and the frontend can be built against it. No database, no external calls, no LLM.

### How to structure stubs, so layer 3 only swaps implementations

Per module:
- `Repositories/I<Module>Repository.cs` defines the data operations; `Managers/<Module>Manager.cs` the operations the endpoints need.
- `Repositories/Sample<Module>Repository.cs` returns realistic, deterministic in-memory sample data
  (use a few real-looking titles: e.g. a Telugu thriller, a Korean drama, a Hollywood movie).
- `Endpoints/<Module>Endpoints.cs` holds minimal API route groups (`MapGroup("/api/<name>")`, `.WithTags(...)`, `.WithName(...)`)
  and calls the service only.
- HTTP request/response records go in `BusinessObjects/` (or `Endpoints/` when only the endpoint uses them). Types other modules need go in `.Contracts`.
- Register the stub in `<Module>Module.RegisterServices`, then call the endpoints from `MapEndpoints`.
- In layer 3, add the database repository next to the sample one. The manager and endpoints don't change.

### Common conventions

- Paging: `page` (1-based), `pageSize` (default 24, max 100); list responses use `PagedResult<T>`.
- `country` = ISO 3166-1 alpha-2 (`US`, `IN`); `language` = ISO 639-1 (`te`, `hi`, `ta`, `ml`, `ko`, `en`).
- Enums are serialized as camelCase strings (already configured in `Program.cs`).
- Errors: ProblemDetails; 404 for unknown ids; 400 for invalid input.
- User endpoints use `/me`. Until auth exists, resolve the current user from a fixed demo user id
  (put a small `ICurrentUser` abstraction in BuildingBlocks so real auth can replace it later).
- Admin endpoints are under `/api/admin/...` and require header `X-Admin-Key` matching config `Admin:ApiKey`
  (an endpoint filter in BuildingBlocks; if no key is configured, admin endpoints return 403).

### Endpoints

**Reference (host)**
- `GET /api/markets` → `[{ country, name, languages[] }]` from configuration (`Markets` section: US, IN).

**Catalog** `/api/catalog`
- `GET /items?q&kind&language&genre&yearFrom&yearTo&minRating&sort(popularity|rating|newest|title)&page&pageSize`
  → `PagedResult<CatalogItemSummary>`: `{ id, kind, title, originalTitle, originalLanguage, releaseYear, posterPath, voteAverage, genres[] }`
- `GET /items/{id}` → details: summary fields + `overview, releaseDate, runtimeMinutes, backdropPath, voteCount, externalIds{source:value}, terms[{vocabulary, code, displayName, source, confidence}], attributes`
- `GET /kinds` → `[{ code, displayName }]`
- `GET /vocabularies` → `[{ code, displayName, description }]`
- `GET /vocabularies/{code}/terms` → `[{ code, displayName }]`

**Availability** `/api/availability`
- `GET /items/{itemId}?country=US` → `{ itemId, country, offers[] }`, where each offer is
  `{ providerId, providerName, accessType(subscription|free|ads|rent|buy), price?, currency?, quality?, deepLink,
     availableFrom?, availableFromKind(published|firstObserved), leavingOn?, leavingKind(confirmed|predicted)?,
     source, lastVerifiedAt }`
- `GET /providers?country=US` → `[{ id, name, logoPath, accessTypes[] }]`
- `GET /changes?country=US&since=2026-11-01&type(added|leaving)` → `PagedResult` of `{ itemId, title, providerId, providerName, changeType, effectiveDate, dateKind, observedAt }`

**Releases** `/api/releases`
- `GET /calendar?country=US&channel(theatrical|ott)&from&to&language&page&pageSize`
  → `PagedResult` of `{ itemId, title, kind, posterPath, country, channel, providerId?, providerName?, releaseDate, confidence(confirmed|tentative), source }`
- `GET /items/{itemId}?country=US` → all release events for the title in that country.

**Discovery** `/api/discovery`
- `POST /search` body `{ query, country }` → `{ interpretedFilters, needsClarification, clarificationQuestion?, results[] }`
  - `interpretedFilters` = `{ kinds[], languages[], genres[], moods[], excludeGenres[], yearFrom?, yearTo?, minRating?, providers[], country, maxRuntimeMinutes? }`
  - `results[]` = `{ item: CatalogItemSummary, availableOn[] (provider names in that country), reason }`
  - Stub: return fixed interpreted filters and results for the blueprint's example
    ("Telugu suspense thriller after 2020, rated 7+, on Netflix or Prime in the USA, no horror").
- `GET /items/{itemId}/similar?country=US` → `[{ item, availableOn[], reason }]`
- `GET /feed?country=US` → home rows `[{ key, title, items[] }]`, e.g. trending, new on your services, leaving soon.

**Users** `/api/users`
- `GET /me` → `{ id, displayName, email, country, createdAt }`
- `GET /me/preferences` / `PUT /me/preferences` → `{ country, languages[], favoriteGenres[], dislikedGenres[], providerIds[] }`

**Watchlists** `/api/watchlists`
- `GET /me?page&pageSize` → `PagedResult` of `{ itemId, title, kind, posterPath, addedAt, availableOn[] }`
- `POST /me/items` body `{ itemId }` → 201 with the entry (409 if already present)
- `DELETE /me/items/{itemId}` → 204 (404 if not present)

**Notifications** `/api/notifications`
- `GET /me?unreadOnly&page&pageSize` → `PagedResult` of `{ id, type(availableNow|leavingSoon|released), itemId, title, message, createdAt, readAt? }`
- `POST /me/{id}/read` → 204
- `GET /me/settings` / `PUT /me/settings` → `{ email: bool, push: bool, types[] , leavingSoonDays }`

**Ingestion (admin)** `/api/admin/ingestion`
- `POST /tmdb/{mediaType(movie|tv)}/{tmdbId}` → `{ tmdbId, mediaType, catalogItemId?, status(created|updated|unchanged|notFound|failed) }`
- `POST /tmdb/theatrical` body `{ country, pages }` → the movies now playing and coming soon to a country's cinemas.
- `POST /tmdb/streaming` body `{ country, pages }` → the movies with a digital (streaming) release date in a country, upcoming
  (next 90 days) and recent (last 60 days) fetched as separate lists; this is what feeds "New on streaming" and "Coming to
  streaming". Nothing runs it on a schedule: `scripts/import-starter-catalog.sh` does (re-run it to refresh dates).
- `POST /tmdb/discover` body `{ mediaType, originalLanguage?, releasedFrom?, releasedTo?, pages }` → summary counts plus outcomes.

**Enrichment (admin)** `/api/admin/enrichment`
- `POST /items/{itemId}/tag` → `{ itemId, status(queued), terms[] }` (stub returns sample AI terms such as `pacing:slow-burn`, `mood:tense`).

### Layer 2 done when

- All endpoints above appear in `/openapi/v1.json` with correct schemas.
- An integration test project (`tests/Scoutzo.Api.Tests`, `WebApplicationFactory<Program>`) calls each endpoint once and checks status code and shape.
- `dotnet build` and `dotnet test` are green (architecture tests included).
- Then **stop for review** before layer 3.

## 8. Layer 3 notes (already designed; implement only after layer 2 review)

- **Catalog tables:** `Items` (Guid v7 id, KindCode, Title, OriginalTitle, OriginalLanguage, Overview, ReleaseDate, ReleaseYear,
  RuntimeMinutes, PosterPath, BackdropPath, AttributesJson with an ISJSON check, VoteAverage, VoteCount, Popularity, CreatedAt, UpdatedAt),
  `ContentKinds`, `Vocabularies`, `TaxonomyTerms` (unique VocabularyCode+Code), `ItemTerms` (PK ItemId+TermId+Source; Confidence),
  `ExternalIds` (PK Source+Value), `OutboxMessages`. Migrations history table per schema.
- **Catalog contracts:** `ICatalogImporter.UpsertAsync(ImportedCatalogItem)`; `ICatalogQueries` (FindIdByExternalId, GetSummaries);
  events `CatalogItemCreated`, `CatalogItemContentChanged`. Popularity and vote changes do not raise content-changed.
- **Outbox:** a SaveChanges interceptor turns events raised by aggregates into OutboxMessages in the same transaction;
  an `OutboxProcessor<TContext>` background service per module publishes them via an in-process dispatcher (at-least-once, idempotent handlers).
- **TMDB:** v4 bearer read token, typed HttpClient with `AddStandardResilienceHandler`, snake_case JSON; `movie/{id}` and `tv/{id}`
  with `append_to_response=external_ids`; `discover/movie|tv` with `with_original_language` and date filters.
  Source ids `movie:{id}` / `tv:{id}`; genres slugified into the `genre` vocabulary.
- **Local dev DB:** SQL Server 2025 container (`mcr.microsoft.com/mssql/server:2025-latest`) via `docker-compose.yml`
  (x64 image; on Apple Silicon it runs under Rosetta). Azure SQL Database later: only the connection string changes.
