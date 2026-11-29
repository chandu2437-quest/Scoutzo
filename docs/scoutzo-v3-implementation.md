# Scoutzo V3: implementation record and tracker

Source: *Scoutzo V3 — Context-aware discovery & connected travel planning* (coding-agent spec, 2026-11). This file maps the
spec onto the existing code, records decisions and conflicts, and tracks P0 → P1 → P2. Update it with every V3 change.

## 1. Inventory (before V3)

| Area | What exists | V3 use |
|---|---|---|
| Web routes | `/`, `/discover/[occasion]` (7 occasions), `/experiences/[id]`, `/restaurants`, `/activities`, `/movies`, `/browse`, `/releases`, `/title/[id]`, `/plans*`, `/p/[token]`, `/i/[token]`, auth pages | `/discover/[occasion]` becomes the workspace (same URL; old idea URLs unchanged) |
| Occasion page (before) | Editorial idea grid ("Top picks"), weekend collection tiles (a second grid), filter chips, "Plan it now" row | Replaced by direct results when `V3.Workspaces` is on; ideas follow as "More ideas" |
| Places | `IPlacesProvider` (Google Places, Ingestion); `POST /api/discovery/places/browse` (category + kind or text, area or point) | Every workspace places section (cinemas = activity kind `movies`) |
| Showtimes | MovieGlu (`IShowtimeProvider`, US evaluation key, 75 requests total), `POST /api/discovery/showtimes`, now-showing list | "In cinemas near you" films; showtimes near the picked cinema on request only |
| Streaming | TMDB watch providers (JustWatch) via Availability; catalog popularity | "Or stream at home" / "Something to watch" films |
| Routing / weather | HERE (`IRoutingProvider`), WeatherAPI (`IWeatherProvider`), labelled estimate fallback | P1 trips (route matrix), already on Home |
| Plans | Plan Builder (`/plans/new?handoff=1`), save/share/RSVP/reminders, `clientDraftId` idempotency, If-Match | Workspace "Make it a plan" hands picks to the builder (no new save contract) |
| Auth / prefs | Identity cookie, preferences (interests, cuisines, genres, languages, streaming services), recent searches | Unchanged |
| Flags | Microsoft.FeatureManagement (`LiveData.*`) | New `V3.*` flags (below) |
| Settings | `config/appsettings*.json` checked at start and in the build (`SettingsTests`) | New sections `Context`, `NagerDate` |

## 2. Spec → code mapping

| Spec item | Where | Notes |
|---|---|---|
| Context module | `src/Modules/Context` (new, `scripts/new-module.sh`) | Holidays, long weekends, campaigns, V3 flags |
| `GET /api/discovery/home` | `GET /api/context/season` + existing home sections | Home composes cached sections; no single aggregate endpoint yet |
| RegionalHoliday | Nager.Date (US, live, cached 24 h) + India fixed national holidays + `Context:Holidays` (verified entries with source) | No DB table yet: nothing to store beyond the feed and config |
| SeasonalCampaign | Computed: window = holiday − `Context:CampaignDaysBefore` (14) … end of its long weekend, in the viewer's zone | Occasions per campaign: long weekend → vacation, weekend, date night |
| OccasionWorkspace, RelatedResults, AnchorSelection, PlanSummary, LocationScopePicker | `web/src/components/occasion-workspace.tsx`, logic in `web/src/lib/workspace.ts` (pure, unit-tested), sections per occasion in `web/src/lib/workspaces.ts` | |
| `POST /api/discovery/related` | Client-side: each section re-searches `places/browse` around the anchor | Stateless; the request revision is the section's search key (stale answers dropped) |
| DiscoverySession / DiscoverySelection | Browser state + `localStorage` (`scoutzo-workspace-{occasion}`, 24 h expiry) | Signed-in persistence = saving the plan |
| SeasonalFeed, ContextHeader | `web/src/components/seasonal-home.tsx` (category shortcuts + campaign banner) | |
| Trips module | `src/Modules/Travel` (new, `scripts/new-module.sh`; schema `travel`) | Destination catalogue, spatial search, trip discovery |
| Destination | `travel.Destinations` (editorial seed, 47 US + 46 India): name, region, `geography` point, trip styles, usual nights, best months, summary | Seeded by migration; the same list is served from memory without a database |
| `POST /api/trips/discover` | `TripsManager` | origin, optional destination, days, people, mode, budget, styles, start date, max drive hours, sort → candidates, near misses, widen suggestions, assumptions; with a destination also its outline and search area |
| `GET /api/trips/options`, `GET /api/trips/destinations` | `TripsManager` | Currency, budget slider bounds, styles and modes per country; the catalogue for the From / To pickers |
| `POST /api/trips/itinerary`, `/replace` | Not built (P1) | Slice 2 returns a day-by-day **outline** (kinds of things, no venues or times) |
| TripPreferenceBar, BudgetSlider, DestinationGrid, useTripPreferences | `web/src/components/trip-workspace.tsx`, `budget-slider.tsx`; logic in `web/src/lib/trips.ts` (pure, unit-tested); page `/trips` | Preferences live in the URL |
| UniversalSearch (destinations) | `HeaderSearch` gains "Trips" (`/trips?q=` opens the destination of that name) | Only when `V3.Trips` is on |

## 3. Decisions and conflicts

- **Holidays, India:** Nager.Date has no India data (checked 2026-11-25). India gets its fixed-date national holidays
  (Republic Day, Independence Day, Gandhi Jayanti) and Christmas (fixed-date gazetted holiday). Regional and lunar
  festivals (Sankranti, Diwali, …) are added only from a published list via `Context:Holidays` with the source named.
  DoPT's 2027 gazetted list exists (O.M. F.No. 12/2/2023-JCA, 16 Jul 2026) but wasn't transcribed: it needs the
  official PDF, plus state lists for regional holidays. **Owner task.**
- **Events shortcut:** hidden until an events provider covers the country (no Ticketmaster key yet). No fake events.
- **Anchor rule:** the newest pick with a place centres the other sections; a film alone never does. Choosing another
  explore area is a newer intent and re-centres everything until the next pick. Locked picks are never replaced or
  removed; far picks (> 8 km straight line) get "N mi from X (straight line)".
- **Explore location** (city, near me for this visit, typed area) never writes the location cookie or profile.
- **Expandable results:** sections show 6 (films 12) and "Show N more" from the loaded results (up to 20 from one
  provider call). Cursor paging needs provider page tokens in `places/browse`: P1.
- **Accessibility:** the light theme's accent `#b97800` failed WCAG AA contrast (3.4–3.65:1). Changed to `#8f5d00`
  (5.3–5.6:1) site-wide; the dark theme is unchanged.
- **Rate limit:** `/place-photo` no longer counts toward the 120 pages-a-minute limit (a workspace shows dozens of photos).
- **Spec palette** (forest/green) not adopted: the spec says to use existing tokens after inspection.
- **Trip costs (slice 2):** no licensed price source exists for stays, food, activities, flights or trains, so none is
  shown as a number. The only figures are for driving: time from straight-line distance (`Travel:Countries:*:RoadFactor`,
  `DriveKmPerHour`) and fuel as a range (`FuelCostPer100Km`, with `FuelAssumption` shown to the traveller). Both are
  labelled estimates. Everything else is listed as "Not priced yet". Budget fit (25% of the spec's ranking) is left out of
  the score until stays are priced; the budget only excludes a drive whose fuel alone exceeds it (shown as a near miss).
  **The fuel and speed assumptions are editorial settings: owner to review** (`config/appsettings.json` → `Travel`).
- **Drive limit:** one way, 1 + 1.5 h per day of the trip (2.5 h for a day trip, 7 h for 4 days), at most 10 h; the
  traveller can set their own. Up to 35% over is a near miss with the trade-off stated; further is left out. Nothing is
  relaxed without a tap ("Widen one thing").
- **Flights and trains:** no times or fares. Flying is offered beyond 300 km for trips of 2+ days, with a Google Flights
  search link. Destinations without an airport (national parks) can appear under "Fly": the catalogue has no airport
  links yet (P1).
- **Spatial filtering:** `geography::STDistance` through EF Core + NetTopologySuite (LINQ, no SQL strings), with a spatial
  index created in the migration. Answers are cached in memory (`Travel:CacheMinutes`, 60) so searches don't keep the
  serverless database awake. The starting city is matched to the catalogue first; otherwise one places-provider city
  lookup, cached a day.
- **Destination photos:** none yet (cards show a style tile). Unsplash photos need the pick-and-credit pass
  (`scripts/photos`). **Owner task / P1.**
- **Trip → plan:** not in slice 2. Plans hold one date; a multi-day plan comes with the P1 itinerary.
- **Vacation occasion:** `/discover/vacation` redirects to `/trips` when `V3.Trips` is on.
- **Known accessibility issue (existing, site-wide):** `PlaceCard` is a button that contains links, with small map
  links (axe: nested-interactive, target-size). It predates V3 and is excluded from the trips page check; fix in P1.
  Its "Open" label's contrast was fixed (emerald-700).
- **Showtimes quota:** never fetched automatically; one request per "Showtimes" tap, cached 30 min by the API.

## 4. Feature flags (`config/appsettings.json` → `FeatureManagement`)

| Flag | Default | Turns on |
|---|---|---|
| `V3.Workspaces` | on | Occasion pages open on results (Tonight, Weekend, Date night, Movie night, Stay in) |
| `V3.SeasonalHome` | on | Home's category shortcuts and holiday banner |
| `V3.Trips` | off (on in Development) | `/trips`, Trips in the header search, Home's Trips links and the vacation redirect. The `/api/trips/*` endpoints answer either way |

The web reads them from `GET /api/context/features` (cached minutes); if the API can't answer, everything stays off and
the existing screens show.

## 5. Tracker

### P0

| # | Item | Status |
|---|---|---|
| P0.1 | Inspect repo, inventory routes/providers, feature flags | ✅ (this file, `V3.*` flags) |
| P0.2 | Direct occasion workspaces (no second occasion page) | ✅ Tonight, Weekend, Date night, Movie night, Stay in. Vacation → slice 2; Surprise me unchanged |
| P0.3 | Location override (explore city / near me / area) | ✅ per workspace; per-section scope and radius slider: P1 |
| P0.4 | Contextual search | ✅ header search covers movies, restaurants, activities and (with `V3.Trips`) destinations |
| P0.5 | Seasonal feed (holidays, long weekends, campaigns) | ✅ US (Nager.Date) + India fixed national; regional India pending verified calendar |
| P0.6 | Budget slider + numeric input, optional destination, compact preferences | ✅ `/trips` behind `V3.Trips`: slider with keyboard steps, typed amount (also outside the range), group / per person on one canonical total, USD and INR; To is optional; days, people, mode, styles, More filters |
| P0.7 | Expandable results | ✅ Show more within loaded results; cursor paging P1 |
| P0.8 | Connected selection state | ✅ anchor, lock, conflicts, stale-answer guard, device persistence |
| P0.9 | Spatial filtering (SQL geography) | ✅ destinations by `STDistance` with a spatial index; places still come live from Google |

### P1 / P2

| Item | Status |
|---|---|
| Destination catalogue | ✅ seeded in slice 2 (no airports, attractions or photos yet) |
| Route matrix (HERE) for the shortlist, estimated budgets for stays and food, multi-day itinerary with times, replace/lock, save/share as a plan | ⬜ |
| Partner submissions/moderation, provider health, weather/departure reminders, analytics | ⬜ |
| Live hotel/flight/event providers, commercial redirects, AI refinement | ⬜ (needs contracts and pricing) |

## 6. Acceptance tests

| Test | Where | Status |
|---|---|---|
| A. Home → Movie Night results in one click | `web/e2e/v3-p0.spec.ts` | ✅ desktop + mobile |
| B. Cinema → food refresh; food first → cinemas | e2e + `web/src/lib/__tests__/workspace.test.ts` | ✅ |
| C. Area override keeps profile city; locked picks kept with warning | e2e + unit | ✅ |
| D. Budget slider | — | ⬜ slice 2 |
| E. Blank / given destination | — | ⬜ slice 2 |
| F. Four-day itinerary | — | ⬜ P1 |
| G. Provider failure → honest fallback | `ContextTests` (holiday feed down), workspace "couldn't be loaded · Retry" | 🟡 |
| H. Holiday campaigns expire in the regional zone | `tests/Scoutzo.Api.Tests/ContextTests.cs` | ✅ |
| I. Guest saves draft; auth, sharing, reminders unchanged | existing API tests; handoff to the builder | 🟡 no new e2e yet |
| J. 390 / 1440 px, no clipping, WCAG AA, keyboard | e2e (no sideways scroll, axe WCAG 2.2 AA on `main`, Enter picks) | ✅ for workspace pages |

**Running the e2e tests:** start the API and `npm run dev`, then `cd web && npm run e2e` (uses installed Chrome; real
providers, a few Google searches per run, no showtimes requests). Unit tests: `npm test`. Screenshots are written to
`docs/screenshots/v3/` (`home`, `home-season`, `movie-night`, `movie-night-conflict`, `date-night`, each `-desktop` and
`-mobile`).

## 7. Measured performance (local dev server, warm caches, 2026-11-25)

Time from navigation to first results (Playwright, 3 warm runs): Home 0.20–0.48 s; Movie Night 0.95–1.13 s; Date night
0.97–1.46 s. Dev mode is unoptimised; production should be faster. Target < 2 s cached: met locally.

## 7. Slice 2 checks (2026-11-27)

- .NET: API tests cover trips in memory (`TripsTests`: options, catalogue, candidates and honest costs, per person = group,
  near misses and widening, a chosen destination by road and by air, styles, INR, sorting, unknown starting city,
  validation) and in SQL Server (`TravelDatabaseTests`: same catalogue; SQL distances within 0.5% of the in-memory ones).
  `ApiShapeTests.No_two_dtos_share_a_name` is new: two modules' DTOs of one name would share an OpenAPI schema.
- Web unit (`npm test`): `trips.test.ts` (budget arithmetic, URL round trip, newest-answer guard, widening).
- Playwright (`npm run e2e`, 1440 px and 390 px): D (budget by keyboard, typing, per person, USD/INR, last search wins),
  E (blank destination → several; a destination → outline and places; Back returns; far → by air, no invented fare),
  nothing-fits widening, reaching trips from Home / vacation / header search, accessibility.
- Screenshots: `docs/screenshots/v3/trips-*`, `trips-destination-*`, `trips-india-*`.
