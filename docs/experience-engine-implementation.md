# Dynamic experience engine

Implementation record for *Dynamic Experience Discovery & AI Intelligence Engine* v1.0
(`Scoutzo_Dynamic_Experience_AI_Implementation.docx`). Its §18 asks for API schemas, feature flags, migrations, provider
dependencies and decisions to be recorded here.

## Decisions (owner, 2026-11-23)

- **Keep the current look.** The spec's forest / lime / cream palette is not adopted; its layouts are built with our tokens.
- **First templates** are the ones today's data supports:
  - Dinner & a movie
  - Activity & food
  - Dessert & a walk
  - Market & brunch
  - Museum afternoon
  - At-home movie night

  Live Music Night follows once Ticketmaster is connected.
- **Weather:** the National Weather Service API for the US. India is to be decided (the owner is checking providers).
  Weather-dependent templates (picnic, hike, stargazing, kayaking) wait until then.
- **Travel times:** labelled estimates from distance for now. The owner is checking Google Routes.
- **No SQL writes per generation.** The spec's `ExperienceGenerationRun` and `ExperienceRecommendation` rows would wake the
  serverless database on every guest generation (see `docs/deployment.md`, SQL free offer). Instead:
  - candidates and runs stay in memory or the browser, and go to logs;
  - only saves (real plans) and signed-in feedback are written.

## Compatibility inventory (what the engine reuses)

| Spec piece | Existing code |
|---|---|
| Occasion cards, `/discover/[occasion]`, filters in the URL | `web/src/app/discover/[occasion]`, `ReferenceData.Occasions` |
| Deterministic ranking with reasons | Discovery `Scoring` / `RecommendationManager` (`/api/discovery/recommend`) |
| Composed itineraries (anchor plus nearby partner, timeline) | Discovery `EveningPlanManager` (`/api/discovery/combination`) |
| Places with hours, rating, price level | Ingestion `IPlacesProvider` (Google Places, field-mask cost rules) |
| Screenings, booking links | `IShowtimeProvider` (MovieGlu; production flag off) |
| Events | `IEventProvider` (Ticketmaster; awaiting a key, branch `events-ticketmaster`) |
| Streaming availability per country | Availability module (TMDB / JustWatch) |
| Provider registry (region, flag, capability) | Ingestion `ILiveDataCoverage` / `LiveDataRegistry` |
| Save, validate, schedule, share, RSVP, reminders | Plans module, Plan Builder, `PlanScheduleDialog`, Worker |
| Guest draft kept through sign-in | Plan Builder device draft and idempotent `clientDraftId` create |
| City and position | Location cookie (country, region code, city; no coordinates), browser zone cookie |

## Step 1 (this PR): template registry and planning context

- **Templates** (Experiences module):
  - **Tables:** `ExperienceTemplates` (slug + version unique, at most one active version per slug), `…Steps`, `…Occasions`
    and `…Rules`. The `ExperienceTemplates` migration is additive and seeds the six templates (`TemplateSeedData`).
  - **Steps:** key, label, kind (`place`, `screening`, `event`, `streaming`, `atHome`), the data each needs (`places`,
    `screenings`, `events`, `streaming`, `routes`, `weather`; none at home), required or optional, fixed start (the anchor),
    minimum / default / maximum minutes, and the place search phrase.
  - **Rules** the composer enforces: `opening-hours`, `arrival-buffer`, `travel-buffer`, `time-window`,
    `screening-required`, `streaming-in-country`, `daylight` (a warning only).
  - **Links:** each template plans an existing idea (`IdeaSlug`), so idea links keep working.
  - **Changing one:** add a version; an active version is never edited.
  - **Serving:** from memory, refreshed every 10 minutes (`TemplateRepository`), so composing never queries SQL per request.
  - **Access:** the contract is `IExperienceTemplates` (`ListActiveAsync(occasion)`, `GetAsync(slug, version)`); the API is
    `GET /api/experiences/templates?occasion=`.
- **Context** (Discovery `ExperienceContextManager`): `POST /api/discovery/context` with
  `{country, region?, city?, latitude?, longitude?, timeZone?}`.
  - **Where:** the viewer's rounded position, else the city's centre. Each answer carries the city id (Google place id),
    `locationSource` (position / city / none) and a `near` label. A precise location is never inferred.
  - **When:** the browser's zone, else the state's main zone (US table; split states use their most-populated zone), else
    the country's. The answer includes the local date and time and the UTC offset.
  - **Units:** currency and distance unit come from the market (US: USD and miles; India: INR and km). Currencies are never
    converted; distances are computed in meters.
- **City lookup:** `IPlacesProvider.FindCityAsync`, a Google Text Search for a `locality` asking only for id, name and
  location (the Text Search Pro tier, cheaper than place searches). It's cached a day per city by `CityPoints`, and unknown
  cities for an hour. `CityPoints` (used by showtimes, now-showing and events) now searches around the city's centre
  instead of the first cinema found there.

## Next steps

2. Composer and validator, and `POST /api/experiences/generate`.
   - **Steps:** fixed-time anchors first, then nearby partners in bounded batches.
   - **Checks:** opening hours from Google's structured periods, overlaps, travel estimates plus buffers, budget with
     "incomplete estimate".
   - **Result:** up to three distinct candidates (best match, value, special), each with evidence, source and checked time.
3. Preferences and itinerary pages, save into the Plan Builder, and the guest flow (the spec's P0 acceptance tests).
4. Replace a step (locked steps kept), and evidence / "last checked" labels.
5. Home rework; occasion pages switch to generated candidates.
6. Later: weather (NWS), live-event specials, optional AI naming and ranking.
