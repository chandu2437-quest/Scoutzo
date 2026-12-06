# Live data: events, showtimes, booking links, prices

Implementation notes for *Scoutzo Live data, showtimes & ticket booking* v1.1 (with the reminders/notifications
sections, `Scoutzo_External_Integrations_Ticketing_Reminders_v3.docx`). Its §8 asks for provider decisions and deviations
to be recorded here.

## Status

| Step | State |
|---|---|
| 1. Foundation: regional provider registry, feature flags, "Cinemas near you" | ✅ built (no keys needed) |
| 2. US events via Ticketmaster Discovery API | waiting for an API key |
| 3. Showtimes: MovieGlu adapter (showtimes, booking links, add showtime to plan) | ✅ built; sandbox locally, US evaluation key verified; production off |
| 4. Notifications P0 (inbox, RSVP / plan-change notifications, preferences) | not started |
| 5. India events (BookMyShow / District / PVR INOX) | partnership inquiry; no open API |

## Provider findings (2026-11-22, from public docs; confirm with each provider)

- **Ticketmaster Discovery API:** US, CA, MX, AU, NZ, UK, IE and other European countries; **India isn't listed**.
  Price ranges are documented only for US, CA, AU, NZ, MX. The International Discovery API is closed to new keys.
- **International Showtimes:** claims 120+ countries and a booking deep link per showtime; billed per market per month,
  7-day trial. India coverage for ticketing links is mentioned only in an older article; ticket prices aren't confirmed.
- **MovieGlu** (evaluation keys received 2026-11-23): US evaluation key (75 requests in total) plus a free sandbox
  (territory XX, 10,000 requests/month, placeholder cinemas around -22;14, non-commercial use).
  - **Showtimes:** times per format ("Standard", …) with start and end, cinema name, address and coordinates.
  - **Prices:** **no ticket prices** in any response we've seen.
  - **Booking links:** `purchaseConfirmation` returns a link per screening. US links are `http://relay.mvtx.us/…` (a
    MovieTickets relay that redirects itself to https).
  - **Real check** (Dallas, *Clayface*, 2026-11-23): matched by IMDb id, 10 cinemas (Cinépolis Victory Park, AMC NorthPark 15, …).
  - **India:** needs its own key; the evaluation covers only the US.
- **India cinemas and events:** BookMyShow, District and PVR INOX offer no open API. Scrapers exist, but the spec forbids them.
- **Google Places** (already licensed) lists cinemas (type `movie_theater`) but has no showtimes.

## What step 1 added

- **Registry** (Ingestion): `ILiveDataCoverage` (Contracts) answered by `Managers/LiveDataRegistry`. Adapters implement
  `ExternalServices/LiveData/ILiveDataSource` (id, name, attribution, capabilities, `IsConfigured`).
  - **When a provider is used:** only when all four hold:
    - its credentials are set;
    - `LiveData:Providers:{id}:Countries` lists the country (its licence territory);
    - the flag `FeatureManagement:LiveData.{id}` is on (Microsoft.FeatureManagement);
    - nothing usable has a lower `Priority`.
  - **Capabilities:** `eventSearch`, `showtimes`, `bookingLinks`, `priceRanges`. An unsupported capability is reported, never
    simulated.
  - **Today:** no adapters are registered, so every capability is unsupported everywhere.
- **API:** `GET /api/discovery/live-data?country=US|IN` → `{country, capabilities[{capability, supported, providerName, attribution}]}`.
- **Web:** a "Cinemas near you" panel on a movie's page while it's in cinemas in the viewer's market. "In cinemas" means a
  theatrical release in the last 42 days, the same rule as the status action.
  - **Cinemas:** up to 6 real cinemas (the Activities page's Cinemas kind) near the viewer if location is already allowed,
    otherwise in their city; "See all" goes to `/activities?q=movies`.
  - **Wording:** it says up front that showtimes and ticket prices aren't connected and links a showtimes web search. It
    never implies the movie plays at a listed cinema.
  - **Cost:** it loads only when scrolled into view (one Google search, tab-cached).

## What step 3 added (MovieGlu)

- **Adapter:** `ExternalServices/MovieGlu/MovieGluClient` (`ILiveDataSource` + `IShowtimeSource`; capabilities `showtimes`,
  `bookingLinks`).
  - **Settings:** `MovieGlu:Client` and `MovieGlu:Territories:{US|IN|XX}:ApiKey` / `:Authorization` (user-secrets / Key
    Vault). `MovieGlu:Sandbox` sends every request to territory XX at the sandbox location; results are flagged `isTestData`.
  - **Matching:** IMDb id first (`catalog.ExternalIds` "imdb"); otherwise only an exact, unique title, and never against a
    different id.
  - **Title-search fallback:** `filmsNowShowing` holds only the 25 most popular films nearby, so a film missing from it is
    looked up with `filmLiveSearch` (cached 6 h) and matched the same way. Example: *Aakasamlo Oka Tara* (Telugu, US
    limited release) near Lewisville.
  - **Caching (quota):** films now showing for 1 h and a film's showtimes for 30 min, in memory, per ~10 km cell. Booking
    links are resolved per click and never cached. At most one retry.
  - **Booking links:** only absolute http(s) links, sent on as https on the same host and path.
- **Contract:** `IShowtimeProvider` (Ingestion.Contracts), answered by `Managers/ShowtimesManager` through the registry
  (null when no provider covers the country).
- **API** (Discovery `ShowtimesManager`, rate limited like places):
  - `POST /api/discovery/showtimes` `{itemId, country, city?, latitude?, longitude?, date?, timeZone?}` → cinemas nearest
    first, formats, `HH:mm` times.
    - **Where:** around the viewer's rounded position, otherwise their city (one Google search for a point).
    - **Dates:** today up to 13 days ahead; today drops screenings that have already started.
    - **Notes:** "not listed" and "no location" each get a note.
  - `POST /api/discovery/showtimes/booking-link` `{country, filmId, cinemaId, date, start, latitude, longitude}` →
    `{url | null, provider, checkedAt, note}`.
- **Web** (`ShowtimesPanel`; `?showtimes=1` shows it for any movie, to try the sandbox): shown when a provider covers the
  viewer's country and the movie is in cinemas in **any** of our markets. Indian films often open in US cinemas the same day
  with no US date in TMDB.
  - **Layout:** a 7-day date strip; cinemas with their formats and time choices (44 px).
  - **Chosen screening:** shown in a sticky summary with "Book on MovieGlu ↗" (resolves the link, then opens it in the same
    tab) and "Add to plan".
  - **Add to plan:** a timed title step with the cinema as its place, starting on the screening's date (a new plan is a
    Movie Night on that date). Nothing records a purchase.
  - **Small print:** "Ticket prices and payment are on the booking site", the source and checked time, "Test data" in the
    sandbox. Countries without a provider keep "Cinemas near you".
- **Switches:**
  - **Production (and UAT):** `config/appsettings.json` turns `FeatureManagement:LiveData.movieglu` on for US; the keys
    come from Key Vault.
  - **Development:** `config/appsettings.Development.json` adds IN with `Sandbox: true`.
  - **Real data locally:** `MovieGlu__Sandbox=false` (spends the evaluation quota).

## Combined "In cinemas" list (TMDB + MovieGlu)

- **Why:** TMDB gives release dates per country but misses limited releases (no US date for many Indian films). MovieGlu
  knows what's actually playing nearby.
- **API:** `POST /api/discovery/now-showing` `{country, city?, latitude?, longitude?}` (Discovery `NowShowingManager`).
  - **Source:** MovieGlu's `filmsNowShowing`, the same cached list the showtimes search uses, so it adds no requests.
  - **Matching:** each film is matched to the catalog by IMDb id. Missing ones are imported from TMDB (`ITitleImporter`, TMDB
    `find` by IMDb id, at most 3 per request); films without an IMDb id are left out.
  - **Result:** catalog titles in MovieGlu's popularity order.
- **City point:** a city becomes a search point via one Google search, cached a day per city (`CityPoints`, also used by
  the showtimes search).
- **Web:**
  - **Fetch:** `getNowShowing(country, city)`, cached for an hour per country and city (never the viewer's position).
  - **Merge:** `combineInCinemas` puts "Near you" titles first (the viewer's language first), then TMDB's recent cinema
    releases without duplicates (dated badges).
  - **Where:**
    - Home's cinema panel and /movies' cinema row, retitled "In cinemas · Showing in {city}" when anything is showing.
    - Title pages, which show showtimes for a film that is showing nearby even without any release date.
  - **Other countries:** without a provider, the release-date list is unchanged.

## Deviations from the spec (and why)

- **ProviderPolicy lives in configuration, not a table.** `LiveData:Providers` plus feature flags cover country, priority and
  enablement. Retention, quota and attribution belong to each adapter until there's more than one provider per capability.
- **Reminders** (spec §15.2 and §18.3) are already built differently:
  - the due time is worked out from the plan on every run, never stored as `DueAtUtc`, so a stale due time can't exist;
  - the Worker runs hourly with a wake-up note rather than every 5 minutes, to keep the serverless database paused
    (spec §19's own concern).

  See AGENTS.md → Reminders.
- **No vendor benchmark yet.** MovieGlu was integrated first because its keys arrived first. International Showtimes can
  be compared later behind the same `IShowtimeSource` (the registry picks by priority per country).
- **Cinema time zone.** Showtimes are cinema-local `HH:mm` without a zone. They're treated as the viewer's zone, since
  cinemas are near them, when filtering today's past screenings and when adding to a plan (in the plan's zone).


## Air Scraper (RapidAPI): flight fares and hotel prices for trips (2026-12-03)

- **What it is:** an unofficial reader of Skyscanner's site (`sky-scrapper.p.rapidapi.com`), not a Skyscanner licence. Flag
  `LiveData.airscraper` is off in production and on in Development; the key (`AirScraper:ApiKey`) is not deployed.
- **Allowance:** the free plan gives 20 requests a month. An airport lookup, a place lookup, a search and a continued
  search each cost one. A first fare search costs 3 to 4 requests, a repeat for other dates 1 to 2; hotel prices 2, then 1.
- **Findings from the saved answers** (trimmed copies in `tests/Scoutzo.Api.Tests/Fixtures/AirScraper`):
  - `v2/flights/searchFlights` often answers "incomplete" with no fares and a `sessionId`; `v2/flights/searchIncomplete`
    then returns them, under `data.itineraries.results` instead of `data.itineraries` (both shapes are read). That answer
    was 5 MB for one route.
  - The price is for the whole party, so the adapter always asks for one adult and labels the fare "an adult".
  - Hotel prices are per night, usually before taxes (`pricePolicy`), with the seller offering the price.
  - `cars/searchCars` answered `Invalid channel 'web'` (a fault on their side), so rental cars keep their links out.
  - Refusals arrive as HTTP 200 with `status: false`.
- **Before production:** a paid plan, the owner's decision on showing scraped prices, the key in Key Vault and
  `infra/main.bicep` (it is listed under `NotDeployed` in `SettingsTests` until then).
