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
| `POST /api/trips/itinerary` | `ItineraryManager` (Travel) | P1: the timed day-by-day itinerary with real places, a stay, hops, warnings and the cost breakdown. Built only when the traveller asks ("Plan the days") |
| `POST /api/trips/replace` | The same endpoint with `choices` (slot → place id) and `avoid` | Stateless: no draft id or revision. The traveller's picks and locks are sent with each request and never moved; the web shows only the newest answer |
| ItineraryDay, ReplaceItem, stay card, cost breakdown | `web/src/components/trip-itinerary.tsx`; logic in `web/src/lib/trip-itinerary.ts` (pure, unit-tested) | Day tabs, timeline, Replace / Lock, Change stay, "Save as a plan" |
| Route matrix for the shortlist | `TripsManager.RouteAsync` through `IRoutingProvider` (HERE) | The best `Travel:RouteTop` (5) drives that fit, and a chosen destination, get a road route; the rest stay labelled estimates |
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
  provider call). **Cursor paging (P1, done):** after the loaded results, "Load more" asks the provider for the next page
  (`cursor` / `nextCursor` on `places/browse`; Google gives up to 60 places in three pages). Each page is one billed
  search, made only on that tap; places already shown are never repeated. The cursor is Google's page token with a
  prefix for which search produced it (typed "t." or plain "p."), because a token only works with the request it came from.
- **Per-section scope and radius (P1, done):** each places section has a "Near … ▾" control: around the picks (default),
  the explore location even when something is picked, or its own typed area; and a distance slider (1, 2, 5, 10, 25 mi
  in the US; 2, 5, 10, 25, 40 km in India; "Any distance" by default). A chosen distance is a limit, not a preference
  (`radiusKm`, 1–50: Google is asked for the box around the circle and places beyond the radius are dropped). It is
  measured from the anchor or position, else the city's centre (the cached city lookup). A typed area has no centre, so
  no distance applies there and the page says so. Only that section searches again. "Along route" and max travel time
  from the spec are not built (need a route for the evening, which the workspace doesn't have).
- **Budget line on the itinerary:** "already above your budget" only when even the low end of what's known is; when only
  the high end is, it says the upper end is above. (A live run showed the old wording overclaiming.)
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
  search link.
- **Airports (P1):** every destination names the airport to fly into (`travel.Destinations.AirportCode|Name|Km`,
  `DestinationAirportData`). An editorial choice checked against OurAirports (public domain, read 2026-11-30): the
  nearest medium or large airport with scheduled service; the main one in cities with several (DFW, IAH, JFK, ORD, LAX,
  SEA); a bigger one where the nearest has little airline service (LIT, VPS, BUF, BGR, ORF, ABQ, FLG, SGU, BZN, FAT,
  RNO; HYD for Srisailam). Shown when flying with its straight-line distance and "Check which airlines fly there";
  the Google Flights link searches to its code. More than 250 km from the destination is a stated trade-off (Big
  Bend). No airlines, routes, times or fares. **Owner to review the choices.**
- **Spatial filtering:** `geography::STDistance` through EF Core + NetTopologySuite (LINQ, no SQL strings), with a spatial
  index created in the migration. Answers are cached in memory (`Travel:CacheMinutes`, 60) so searches don't keep the
  serverless database awake. The starting city is matched to the catalogue first; otherwise one places-provider city
  lookup, cached a day.
- **Destination photos:** none yet (cards show a style tile). Unsplash photos need the pick-and-credit pass
  (`scripts/photos`). **Owner task / P1.**
- **Trip → plan (P1):** "Save as a plan" hands the itinerary to the Plan Builder as one multi-day draft (start and end
  date, each step on its own day; Plans already supported this). Free time isn't a step; the stay is named in the
  check-in step, not linked as a restaurant or activity. The builder holds 30 steps, so a long trip leaves out
  breakfasts first and says so. No cost is carried into a step. The builder now shows the day on later-day steps.
- **Routes (P1):** HERE road time and distance for the best five drives that fit and for a chosen destination, for a
  typical morning (about 8 am local, two days ahead), kept in memory `Travel:CacheMinutes`. A routed drive is judged
  again on its real time (it can become a near miss). Without a provider, or when it fails, the labelled estimate stays.
- **Itinerary (P1), how it is composed:** deterministic C#, no LLM. Four places searches per destination (hotels, tourist
  attractions, restaurants, breakfast), kept in memory `Travel:PlacesCacheMinutes` (10) so replacing a stop or changing
  the stay costs no new search. Each stop goes to the best-rated of the few nearest unused places whose **regular hours
  cover the whole slot**; a place with no published hours may be used but is marked "Hours not published" and called
  out; a closed place is never planned (only the traveller's own pick can clash, and it is kept with a warning). Drive
  days: leave about 8 am, a 15-minute break per two hours; check-in from 3 pm, check-out 10 am (both labelled as usual
  times to confirm). Hops inside the destination are estimates from straight-line distance, labelled, not routes.
  Flights and trains have no times, so those days hold only what doesn't depend on them. Without a date the next
  Saturday is planned, and said.
- **Costs (P1):** fuel is the estimate (now from the road distance when routed). **Food uses Google's own published
  price range per person** (`priceRange`, the same billing tier as our searches: checked against Google's field list
  2026-11-29) at each planned restaurant × people; meals without a range are counted as not priced ("4 of 10 planned
  meals"). Stay, activities, tolls and parking, airfare and train fares are "Not priced yet", never zero. "Known so
  far" adds only the priced lines and says what is not included; the page says it is not a total and cannot tell
  whether the trip fits the budget (only that the known part already exceeds it). No editorial price tables were added.
- **Stays (P1):** real hotels from the places provider with rating; no price, no availability, no booking link beyond
  the map. "Change stay" re-plans what isn't locked around the new one.
- **Sights and trip styles (P1):** besides "tourist attractions", one search per style (at most two: the styles picked
  that the destination suits, else what it is known for): beach, park (nature), museum (city), hiking trail
  (mountains), historical landmark (heritage); food has none. So an itinerary costs four to six places searches.
  Mornings go to the style sights and afternoons to the general ones, and the page says so ("Mornings lean towards
  …"). Tour operators, tour and travel agencies, visitor centres and tourist information are never planned or offered
  (by the provider's category). Sights beyond 35 km of the destination are dropped when at least six are closer.
- **Known limits (P1):** no photos in the itinerary (each would be a billed photo request).
- **Vacation occasion:** `/discover/vacation` redirects to `/trips` when `V3.Trips` is on.
- **PlaceCard accessibility (fixed in P1, site-wide):** the tile was a button containing links with small map links
  (axe: nested-interactive, target-size). Now the place's name is the one button and its `::after` covers the tile, so
  the whole tile still opens the details; Maps and Website are separate 28 px links above it. The trips page check
  no longer excludes the cards. Its "Open" label's contrast was fixed earlier (emerald-700).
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
| P0.3 | Location override (explore city / near me / area) | ✅ per workspace; per-section scope and radius slider ✅ (P1, 2026-11-30) |
| P0.4 | Contextual search | ✅ header search covers movies, restaurants, activities and (with `V3.Trips`) destinations |
| P0.5 | Seasonal feed (holidays, long weekends, campaigns) | ✅ US (Nager.Date) + India fixed national; regional India pending verified calendar |
| P0.6 | Budget slider + numeric input, optional destination, compact preferences | ✅ `/trips` behind `V3.Trips`: slider with keyboard steps, typed amount (also outside the range), group / per person on one canonical total, USD and INR; To is optional; days, people, mode, styles, More filters |
| P0.7 | Expandable results | ✅ Show more within loaded results; then Load more by cursor ✅ (P1, 2026-11-30) |
| P0.8 | Connected selection state | ✅ anchor, lock, conflicts, stale-answer guard, device persistence |
| P0.9 | Spatial filtering (SQL geography) | ✅ destinations by `STDistance` with a spatial index; places still come live from Google |

### P1 / P2

| Item | Status |
|---|---|
| Destination catalogue | ✅ seeded in slice 2 (no airports, attractions or photos yet) |
| Route matrix (HERE) for the shortlist | ✅ top 5 drives and the chosen destination |
| Multi-day itinerary with times, replace/lock, change stay | ✅ `POST /api/trips/itinerary`, `/trips` "Plan the days" |
| Estimated budgets | 🟡 fuel (estimate) and food (provider price ranges); stays, activities, tolls not priced: no licensed source |
| Save/share as a plan | ✅ multi-day draft in the Plan Builder; sharing, RSVP and reminders are the plan's own |
| Airports in the catalogue, sights matched to trip styles, PlaceCard accessibility | ✅ (2026-11-30) |
| Cursor paging, per-section scope and radius | ✅ 2026-11-30 (occasion workspaces) |
| Destination photos (owner picks and credits) | ⬜ owner task |
| Provider health | ✅ 2026-11-30 (`GET /api/admin/providers/health`) |
| Weather in reminders | ✅ 2026-11-30 (departure/traffic reminders not built: see §12) |
| Analytics | ✅ first slice 2026-12-02 (§20): anonymous funnel steps and outbound clicks |
| Partner submissions/moderation | ⬜ (needs an owner decision: who may submit, and who reviews) |
| Live hotel/flight/event providers, commercial redirects, AI refinement | ⬜ (needs contracts and pricing) |

## 6. Acceptance tests

| Test | Where | Status |
|---|---|---|
| A. Home → Movie Night results in one click | `web/e2e/v3-p0.spec.ts` | ✅ desktop + mobile |
| B. Cinema → food refresh; food first → cinemas | e2e + `web/src/lib/__tests__/workspace.test.ts` | ✅ |
| C. Area override keeps profile city; locked picks kept with warning | e2e + unit | ✅ |
| D. Budget slider | `web/e2e/v3-trips.spec.ts` + `trips.test.ts` | ✅ desktop + mobile |
| E. Blank / given destination | `web/e2e/v3-trips.spec.ts`, `TripsTests` | ✅ |
| F. Four-day itinerary | `ItineraryTests`, `web/e2e/v3-itinerary.spec.ts`, `trip-itinerary.test.ts` | ✅ desktop + mobile |
| G. Provider failure → honest fallback | `ContextTests` (holiday feed down), `ItineraryTests.When_…` (places down, place searches failing, routing down), workspace "couldn't be loaded · Retry" | ✅ |
| H. Holiday campaigns expire in the regional zone | `tests/Scoutzo.Api.Tests/ContextTests.cs` | ✅ |
| I. Guest saves draft; auth, sharing, reminders unchanged | `web/e2e/v3-itinerary.spec.ts` (signed out: Save draft asks to sign in, the draft is still there afterwards); existing API tests for auth, sharing and reminders | ✅ desktop + mobile (signing in and importing the draft is covered by the API's `clientDraftId` tests, not by a browser test: a browser sign-up would send a real email) |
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

## 8. P1 itinerary checks (2026-11-29)

- .NET (`ItineraryTests`, 12): the four-day road trip (journeys with times, three nights, meals, sights, hops, every
  cost line, nothing zero), opening hours respected, picks / stay / avoided places, a pick that clashes or can't be
  loaded, no places provider, by air, a day trip, validation. All 355 API and 184 architecture tests pass.
- Web unit (`trip-itinerary.test.ts`, 6): times and prices in words, picks and locks, the multi-day draft and its
  30-step limit. 23 unit tests in all.
- Playwright (`v3-itinerary.spec.ts`, 1440 px and 390 px, real Google and HERE): F end to end, including replace, lock,
  accessibility of the itinerary (fixed: tab date contrast, cost list markup) and saving to the Plan Builder.
  The header-search test in `v3-trips.spec.ts` failed once in a full run and passed on six re-runs (typing before the
  header is interactive): a test timing issue to tighten.
- Screenshots: `trip-itinerary-*`, `trip-itinerary-full-*`, `trip-plan-builder-*`.
- Not measured: time to build an itinerary (first build makes four places searches and one route).


## 9. P1 airports, sights and place cards (2026-11-30)

- .NET: `TripsTests` (every US and India destination names an airport; flying to New Orleans names MSY and searches to
  it; Big Bend's far airport is a trade-off) and `ItineraryTests` (sights follow the styles; tour sellers and visitor
  centres never appear). All 359 API and 184 architecture tests pass.
- Playwright (24 tests, 1440 px and 390 px): a new flying test (`trips-fly-*` screenshots); the trips accessibility
  check now includes the place cards and passes. The header-search test now retypes until the header has hydrated.
  The occasion workspace check on mobile timed out once in a full run and passed on six re-runs (slow provider answer).
- Live check, Houston → Galveston, 3 days: mornings at beaches and Bishop's Palace, afternoons at the Pleasure Pier and
  the Seawall; no tour operators.

## 10. P1 paging and section scope (2026-11-30)

- API: `GooglePlacesClient.SearchPageAsync` (page tokens, strict radius), `BrowsePlacesManager` (`radiusKm`, `cursor`,
  `nextCursor`, the applied `radiusKm`). Tests: `PlacesTests.Paged_searches_…`, `BrowsePlacesTests.More_places_…`,
  `A_chosen_radius_…`, four more invalid-request cases.
- Web: `lib/workspace.ts` (`SectionScope`, `radiusStops`, `appendPage`), `SectionWhere` in `occasion-workspace.tsx`.
  Vitest 28 pass. Playwright "K" (Load more, then Food within 1 mi of Dallas; other sections unchanged; axe; no sideways
  scroll) passes on desktop and mobile; screenshots `section-where-*`.
- Arrow keys on the slider search once the keys rest (450 ms), a drag on release.
- Load more on `/restaurants` and `/activities`: added with provider health (§11).

## 11. P1 provider health (2026-11-30)

- **What:** every call to an outside provider is timed and recorded as answered or failed
  (`BuildingBlocks/Http/ProviderHealth.cs`: `ProviderHealthHandler` on each typed HttpClient via
  `.TrackProviderHealth(id, name, isConfigured)`, outside the retry handler so a retried call counts once). Tracked:
  Google Places, HERE, WeatherAPI, MovieGlu, TMDB, Nager.Date, ZeptoMail.
- **Failure** = timeout, network error, 5xx, 429 or a rejected key (401/403). A 404 or 400 is the provider answering.
  A visitor leaving (request cancelled) is not recorded.
- **Status** from the latest 50 calls: `notConfigured`, `noCallsYet`, `healthy`, `degraded` (the latest call failed, or a
  fifth or more of the latest did), `down` (three failures in a row).
- **Read it:** `GET /api/admin/providers/health` with `X-Admin-Key`: per provider status, calls, failures, median and
  95th-percentile time of recent successful calls, last success, last failure and its kind. A failure is also logged
  (provider, kind, ms).
- **Privacy:** counts and timings only: never a URL, key, search words or position (tested).
- **Limits:** in memory per process. A restart or scale-to-zero starts from zero, each replica has its own, and the
  Worker's calls are logged but not readable from the API. No alerting, quota or cost figures, and no admin page yet.
  Nothing changes for visitors: the existing "couldn't be loaded · Retry" fallbacks are unchanged.
- **Tests:** `ProviderHealthTests` (4). Live locally: Google Places healthy after 72 calls.
- **Also:** `/restaurants` and `/activities` got "Load more" (`ShowMoreList` `after`); Playwright "K2".
- **Browser run:** 27 of 28 passed in the full run; "C" (locked pick, mobile) failed once and passed 6 of 6 when
  re-run alone (3 per screen size). Cause not found: the second mobile flake seen in full runs (see §9).

## 12. P1 weather in reminders (2026-11-30)

- **What:** each reminder email (the day before, 2 hours before) now carries the forecast for the plan's hours at its
  first place with a known position (`PlanWeather`, `RemindersManager.WeatherAsync`). One forecast request per email,
  made by the Worker when it sends; nothing stored; no extra database wake-ups. This is the spec's "recheck weather
  24 h and 2 h before", for plans whose owner turned reminders on.
- **Wording:** a plain line ("Forecast near Lake Park: partly cloudy, 26–27°C, 20% chance of rain (from WeatherAPI.com;
  forecasts change)."), or a "Heads up" with "(check the weather)" in the subject when rain is likely (60%+, the
  composer's threshold) or an official warning is in effect during the plan (its name, word for word). °F in the US.
- **Not classified as outdoor or indoor:** plans don't record that, so every plan with a place gets the line rather than
  a guess about which steps are outside.
- **No line when:** no step has a place, the plan's country can't be told (plans store no country: the currency says
  it, else the time zone for the two markets), no provider covers the country, the forecast has no hours for the
  plan's time, or the provider fails. The reminder goes out as before.
- **Deploy:** the Worker now needs `WeatherApi__ApiKey` (`infra/worker.bicep`, `SettingsTests`). The Worker's template
  is deployed by `scripts/azure/add-worker.sh`, not by the normal deploy: **owner to re-run it**; until then production
  reminders simply have no weather line.
- **Departure / traffic reminders: not built.** They need where the traveller leaves from, and Scoutzo stores no home
  or position (by design: the location cookie holds a city, never coordinates). **Owner decision:** store an optional
  "leaving from" on a plan, or leave this to the Directions links.
- **Tests:** `RemindersTests.A_reminder_carries_the_forecast_…`, `The_weather_line_uses_the_plans_country_…`.

## 13. Trips: search form, dates, and stay / flights / cars on the destination (2026-11-30, owner's request)

- **Form:** one compact row (From, To, Leaving, Returning, Days, People), then mode + longest drive, budget, styles.
  Days and People are typed number boxes (1–14, 1–20). Leaving and Returning are date pickers (the browser's calendar;
  no past dates): the two dates set Days, and Days moves Returning. Only `start` and `days` are stored (URL unchanged).
- **Search again:** the form is a draft. Any change shows "You changed the search" with **Search again** and **Undo
  changes**; results stay for the earlier search until then. Enter in the form searches. Applied at once: opening a
  destination card, Change destination, Sort, the "widen" buttons, Back. (Before: every change searched by itself.)
- **Stay and getting there** (`TripBooking`, on the destination, above the itinerary): real hotels from the places
  provider (name, type, rating; 5 then Show more), each with links to Booking.com and Google Hotels for the trip's dates
  and party, plus Map; flights to the destination's airport on Google Flights (and Kayak when both airport codes and
  dates are known); rental cars on Kayak (at the destination when flying, from the starting city when driving).
  `lib/trip-links.ts` builds the links. The "Stay" tab is gone (the hotels moved up). **Cost:** one more places search
  per destination opened (hotels used to load only when the Stay tab was opened).
- **No prices shown.** The links are plain public searches (no partnership, no commission); the page says prices are on
  those sites. Without a leaving date the links carry no dates and the page asks for one.
- **Owner decisions:** (1) a live price provider for hotels / flights / cars (needs an account, key and terms: none is
  configured); (2) affiliate programmes for the links; (3) an LLM for "details" (no LLM key is configured; AGENTS.md
  names Claude; an LLM may never supply prices, availability or dates).
- **Tests:** Vitest 35 (`trip-links.test.ts` new); Playwright D, E, Flying rewritten for the draft flow, dates and links;
  screenshots `trips-*`, `trips-book-*`. "K" now checks duplicates by map link (two branches of a chain share a name).

## 14. Trips: the suggested plan shows by itself (2026-11-30, owner's request)

- **Suggested plan:** opening a destination builds the itinerary straight away (was: only on "Plan the days"). The
  outline shows only while it builds or if it fails. Heading "Suggested plan", with the journey in one line ("Leave
  8 am Sat 5 Dec, arrive about 3:45 pm · head home …, back about …") taken from the plan's own travel steps.
  **Cost:** each destination opened now makes the itinerary's 4–6 places searches and a route request (the API keeps a
  destination's places in memory `Travel:PlacesCacheMinutes`). **Owner's decision; reverses "only on request".**
- **Stay in the plan:** the stay box links the suggested hotel to Booking.com and Google Hotels for the dates, and says
  check-in is *planned* for 3 pm (a common time; `ItineraryManager.CheckIn`) because hotels' own check-in and check-out
  times aren't in the places provider's data.
- **Hotel list** (now below the plan): the plan's hotel first, marked "In the suggested plan"; each hotel says the two
  nearest places the plan visits with straight-line distance (computed in the browser, no extra searches).
- **Flying:** no flight times exist (no provider), so the plan's flight steps carry no times; nothing is invented.
- **Still not shown:** hotel prices, real check-in/check-out times, flight and car prices: need a licensed provider.
- **Local web server:** it stopped by itself three times today, once mid-run (a wall of "connection refused"
  failures). Cause not found. The earlier single mobile failures in full runs may be the same thing.
- **Tests:** Playwright 28 of 28 after restarting the server; F, E and J updated for the automatic plan.

## 15. Trips: Leave at and Home by (2026-11-30, owner's request)

- **Form:** two optional time inputs beside the dates: **Leave at** (first day, 3 am–8 pm) and **Home by** (last day,
  6 am or later). In the URL as `leave` and `back`; part of the draft, so they offer "Search again".
- **API:** `leaveAt` and `homeBy` ("HH:mm") on `POST /api/trips/itinerary`. A drive leaves at `leaveAt` (8 am when not
  given). With `homeBy`, the last day checks out earlier if needed and keeps a stop only if it ends in time; if the time
  still can't be met the plan says when it gets home and when you'd have to set off (never silently late).
- **Flying and trains:** the times aren't used (no schedules are known) and the plan says so.
- **Tests:** `ItineraryTests.A_drive_follows_the_leaving_time_…` and two bad-request cases; Playwright "Leave at and
  Home by…"; screenshot `trips-times-*`.

## 16. Date and time boxes (2026-11-30, owner's report)

- **Bug:** on `/trips`, typing a time or date didn't move from hours to minutes to am/pm (or month to day to year). The
  form stored something other than what was typed (a time briefly outside 3 am–8 pm on the way to "10" became "none";
  a return date became a number of days), so React rewrote the box on each key and the browser reset its parts.
  **Fix:** `DateTimeInput` shows exactly what is typed while the box has focus and takes the form's value back on blur.
  Playwright "Typing a time or a date…" types key by key.
- **Look, site-wide** (`globals.css`, every `date` / `time` / `datetime-local` input): tabular digits, spacing between
  parts, muted separators, and a calendar / clock icon in the theme's text colour in place of the browser's. The
  pop-up calendar itself is still the browser's own; a custom calendar was not built.
- **Local web server stopping:** found. `npm run typecheck` runs `next typegen` first, and that (like `next build`)
  shuts down a running `next dev`. Use `npx tsc --noEmit` while the dev server is up. The "mobile flakes" in earlier
  full runs coincided with it.
- **Tests:** Playwright 32 of 32, Vitest 35.

## 17. Light, colourful theme and motion (2026-11-30, owner's request)

- **Theme:** light is now the default for everyone (was: dark unless the device asked for light). New light palette:
  violet accent `#6a35e0` (white text on it 6.5:1), lavender-tinted surfaces and borders, soft colour washes behind the
  page (`--page-wash`), and seven tint/ink pairs (`--tint-N` / `--ink-N`) used for the occasion icons. Dark is unchanged
  and still in the ☰ menu; "System" now sets `data-theme="system"`. A browser that had saved "dark" stays dark.
  **Replaces** the earlier decision to keep the amber accent (`#8f5d00`) and not adopt a new palette.
- **Motion** (`globals.css`, off under `prefers-reduced-motion`): pages fade in, cards rise in one after another and lift
  under the pointer, occasion icons pop in, buttons and links ease between states and give when pressed, dialogs rise in.
- **Checks:** the axe colour-contrast checks pass on occasion and trips pages in the new theme. Playwright: 31 of 32 in
  the full run (one timed out waiting for the network in a slow first run), then 14 of 14 for that file on re-run.

## 18. Home: the category boxes are gone (2026-11-30, owner's request)

- The row of boxes at the top of Home (Movies, Dining, Activities, Trips; spec V3 "category shortcuts") repeated the
  header's links, so it was removed. The holiday banner stays.
- Trips was the one link the header lacked: it is now in the header (from tablet width up) and in the ☰ menu, pointing
  at `/discover/vacation` (which goes to `/trips` where the flag is on).

## 19. Acceptance G and I closed (2026-12-02)

- **G, provider failure:** three API tests on `POST /api/trips/itinerary` and `/discover` with failing fakes. Places
  down: the days keep their shape with no venues, "Places aren't available right now…", the drive still routed, fuel an
  estimate, food not priced. Place searches failing: "Some places couldn't be loaded. Try again in a moment." Routing
  down: the drive is a labelled estimate ("estimate from distance") and the days still have venues; every candidate in
  discover is marked an estimate. No code change was needed: the fallbacks were already there.
- **I, guest draft:** the four-day trip test now ends signed out in the Plan Builder: "Save draft" (behind "Review plan"
  on phones) goes to sign-in with the plan notice, and reopening `/plans/new` shows the same journeys and picked place.
- **Left in the tracker:** destination photos (owner), regional India holidays (needs a verified calendar), departure
  reminders (owner decision, §12), partner submissions and analytics, live price providers (contracts), and turning
  `V3.Trips` on in production (owner).


## 20. Analytics, first slice (2026-12-02)

- **What:** a new `Analytics` module. `POST /api/analytics/events` records one anonymous event from a fixed vocabulary:
  funnel steps (`idea_planned`, `trip_searched`, `trip_opened`, `plan_started`, `plan_saved`, `plan_scheduled`,
  `plan_shared`, `calendar_added`) and `outbound_click` (kind of link: maps, directions, website, booking, showtimes,
  streaming, hotel, flight, car, reference; provider as a slug), with the screen and the market. Unknown values are a 400.
- **Decisions (mine, for the owner to confirm):**
  - **No database table.** Events are counted in memory per process and written as one log line each; the log
    workspace is the lasting record. A write per click would keep the serverless database awake (see the cost work).
  - **Nothing personal, by construction:** no user, session, id, address, search text or position is accepted.
  - **On by default** behind `Analytics.Events`; with the flag off events are accepted and ignored.
  - **Said on the About page** ("What Scoutzo counts").
- **Web:** one click listener for the whole app classifies a link out by its host only; funnel steps are single calls
  at the point they succeed. Nothing is counted on account, sign-in or invitation pages.
- **Reading it:** `GET /api/admin/analytics/summary` (admin key) since the process started; in the log workspace,
  lines starting `usage `.
- **Not built:** a dashboard, per-day history outside the logs, conversion rates, attribution to partners
  (needs contracts).
- **Tests:** `AnalyticsTests` (counting, the fixed vocabulary, flag off, admin key and CSRF), `usage.test.ts`
  (screens, link kinds, nothing but the kind leaves the browser). Checked by hand on the local site: a click on a
  title page's TMDB link showed as `outbound_click title reference tmdb US`.
