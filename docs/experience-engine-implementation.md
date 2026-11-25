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

## Step 2: composer (`POST /api/discovery/generate`)

The route lives in Discovery, whose URL segment is `discovery`, rather than the spec's `/api/experiences/generate`:
composition needs Discovery's providers.

- **Request:** `{templateSlug, country, region?, city?, latitude?, longitude?, timeZone?, date?, start?, end?, partySize?,
  budget?, mode?, cuisine?, titleId?}`.
- **Response:** the resolved context, template version, `status` (ready / partial / ideaOnly), `missing` capabilities and
  up to three candidates.
  - **Labels:** Best match, Value (a cheaper Google price level) and Another option.
  - **Steps:** times, venue (Google), screening (MovieGlu ids for booking), evidence (provider, capability, checked time,
    source link) and notes.
  - **Legs:** mode, distance, minutes, buffer and source (HERE or "estimate").
  - **Also:** a weather summary, reasons, warnings and an expiry (30 min with screenings, 2 h otherwise).
- **Window:** the requested or default start, never in the past, within a template's `time-window`. Dates run from today
  to 6 days ahead (forecast range).
- **Templates without an anchor** (activity & food, dessert & walk, market & brunch, museum):
  - **Shortlist:** 5 first venues by rating and distance.
  - **Partners:** one search per later step around them. For each first venue, the nearest partner within 3 km that is
    open for its whole slot (up to 3 tries). The travel leg comes from HERE plus the template's travel buffer, with times
    rounded to 5 minutes.
  - **Optional steps:** one that can't be fitted is listed as skipped, with why.
- **Dinner & a movie:**
  - **Film:** the requested film, or the most popular one showing nearby.
  - **Screenings:** the first screening per cinema that leaves room for dinner, nearest cinemas first.
  - **Restaurants:** searched around each cinema (shared within 2 km).
  - **Timing:** dinner works backwards: show start − arrival buffer (15) − HERE travel, at least the minimum length, and
    open throughout. Dessert follows if something is open.
  - **Without showtimes** (e.g. India until a key): the same venues with **no times** and status `ideaOnly` with
    `missing: ["screenings"]`, never a made-up screening.
- **At-home movie night:** `ideaOnly`, missing streaming: the Availability module has no cross-module query yet.
- **Honesty rules:**
  - **Opening hours:** come from Google's structured hours (added to the search field mask at no extra cost); spans past
    midnight and across the week are handled, and unknown hours are a warning, never assumed open.
  - **Prices:** none are published (`cost.complete = false`). A budget can't be confirmed, and the response says so.
- **Ranking:** spec §9 weights (preference, schedule fit, neutral budget fit since prices are unknown, travel, quality),
  with distinct first venues.
- **Storage:** none. Generations live in the response and logs only.

## Step 3: preferences, itinerary and save handoff

- **Where:** idea pages (`/experiences/[id]`) whose idea has a template (`ideaSlug` = the idea's slug), when the viewer has
  a city: a **Plan it for real** panel (`web/src/components/experience-planner.tsx`). The old "Plan it: dinner → movie"
  pairings are hidden there (one Google search fewer per view); the per-stop place lists stay.
- **Preferences** (defaults editable, no account needed): day (today + 6, the forecast range, in the viewer's zone),
  start ("Earliest that works" or a half hour), people 1–20 (default 2), optional total budget (> 0), cuisine (templates
  with a restaurant step; saved cuisines first), getting around (drive / walk; scooter in India).
- **Generating** only on "Plan it" (never on page view, so crawlers and passers-by cost nothing): server action
  `generateExperience` (`app/actions/experiences.ts`, city and zone from the cookies, never a precise position) →
  `POST /api/discovery/generate`. Submit once (button disabled), Cancel ignores the answer, errors say whether Retry helps
  (429 / failures) or not (400 with the API's message). Status is announced (`aria-live`).
- **Itinerary:** candidate tabs (Best match / Value / Another option / Third option; arrow keys; no refetch), a timeline
  (times, place with Google Maps link, category, rating, price level, today's hours, travel leg with source and spare
  minutes, skipped optional steps with why, "Book on MovieGlu" for screenings via the existing booking-link action, "From
  … checked N min ago"), and a summary (sticky on desktop; a fixed "Customise & save" bar on phones): times and length,
  travel distance, cost "Not published" with the note, a budget warning when prices are unknown, weather and alerts,
  warnings, "Why this plan". Idea-only answers say so and list the missing capabilities; stale answers (past
  `expiresAtUtc`) offer "Check again". Answers stay in the tab's memory for 10 minutes (Back from the builder shows them
  again), never in storage.
- **Save handoff** (spec: "existing Plan Builder → save/share/reminders"): `candidateToDraft` (`lib/experience-plan.ts`)
  makes a builder draft (name, date, start/end, people, budget, area; steps in order with times and durations; Google
  place id + name only; catalog movie as a movie step, the screening's format, cinema and source in its notes; travel noted
  on the step it leads to; costs unknown, never 0), left in `localStorage` under `scoutzo-plan-handoff` and opened with
  `/plans/new?handoff=1`, which reads it once and removes it. An earlier unsaved draft on the device is kept until the
  person chooses ("Use the itinerary" / "Keep my earlier plan").
- **Guest → sign-in:** unchanged builder flow: the draft lives on the device, saving asks to sign in, `?import=1` saves
  it once. **Idempotency:** one `clientDraftId` per candidate per page visit, so saving the same candidate twice makes
  one plan.
- **Checked:** headless Chrome through plan → tabs → Customise & save → builder (Lewisville, real data), no horizontal
  overflow at 390 / 768 / 1440 px.

## Step 4: change one stop, the rest locked

- **API:** `POST /api/discovery/replace-step` (`ExperienceComposer.ReplaceAsync`, in `ExperienceComposer.Replace.cs`),
  rate limited like the other place calls. Stateless (candidates aren't stored): the page sends
  `{templateSlug, country, region?, city?, timeZone?, mode?, cuisine?, stepKey, stops: [{key, start, end, placeId?,
  latitude, longitude}], exclude?}`; the answer is `{stepKey, alternatives: [{step, legIn?, legOut?, reasons, warnings}],
  note?}`.
- **Rules:**
  - Only place steps change; a screening is never moved (pick another show from showtimes).
  - Every other stop is **locked**: its time is never changed.
  - The new venue starts after the previous stop + travel (HERE) + the travel buffer. It ends in time to reach the next
    stop with its buffer (the arrival buffer before a screening). It keeps the step's current length, shortened down to
    the template's minimum if needed, or it doesn't fit.
  - It must be open for its whole slot (unknown hours: warning) and not already started.
  - The current venue, the other stops' venues and `exclude` are left out. Up to 5 alternatives, nearest the neighbouring
    stops first (8 tried at most).
  - A skipped optional step (e.g. dessert after a late film) can be looked for the same way.
- **Trust:** the page's stops are used only for timing and where to search; every alternative comes from the places
  provider now. Request checks: template place step, 1–10 distinct template steps with valid local times and positions,
  up to 50 excluded ids, known cuisine.
- **Web:** "Change" on each place stop (and "Look for dessert" on a skipped one) opens the options under it ("your other
  stops stay as they are"): time, venue (Maps link), category, rating, price level, travel there and on, warnings, "Use
  this", "Show other options" (asks again without those shown) and Close. `applyAlternative` swaps the step and its legs,
  recomputes start / end / length and replaces the old venue's reasons and warnings; Undo restores the previous version.
  Changing is offered on timed, unexpired plans only. A changed itinerary saves as a new plan (the draft id follows the
  venues).
- **Checked:** API tests (dinner retimed backwards with the movie locked, closed venues skipped, later step after travel,
  skipped dessert added, request checks) and headless Chrome on Activity & food in Lewisville (change food, Undo, change,
  Customise & save → the builder has the activity unchanged and the new restaurant).

## Step 5: one tap into real plans

- **Plan links** (`lib/plan-link.ts`, `planLink`): `/experiences/{idea}?plan=1&from=&date=&start=&title=&people=#plan`
  opens the idea page and plans at once (the tap is the request; nothing is generated by merely showing a link). The
  idea page checks each value (`linkChoices`); the planner scrolls to itself, and after each plan the choices are written
  back to the address (`history.replaceState`), so a plan can be reloaded or shared.
- **Occasion pages** (`PlanItNow`, `/discover/[occasion]`): with a city and no filters, a "Plan it now" row of the
  occasion's templates, best fit first (template occasion priorities; at-home templates left out until streaming is
  connected), up to 4, each showing its steps. Dates: today; the coming Saturday on Weekend (today on Sat/Sun); tomorrow
  from 10 pm (`LateHour`), said in the row. The editorial ideas follow unchanged (the "Idea only" fallback).
- **Home:** "Top ideas" cards whose idea has a template link straight into planning ("Plan it →"); the first card's
  nearby preview is unchanged.
- **Film choice** (Dinner & a movie): a Movie picker ("Most popular nearby" + the provider's now-showing list for the
  city, cached an hour); `titleId` goes to `generate`. A movie page's "Dinner + movie" card links with `title=` (the film
  is added to the picker if it isn't in the list).
- **Dead ends:** an empty answer for today offers **Try tomorrow** (same choices, next day, earliest start).
- **Data:** `getPlannableIdeas` joins templates to ideas by slug (cached hours). No API changes in this step.
- **Checked:** headless Chrome (Lewisville): Tonight / Weekend rows and dates, Home links, the movie page link pre-picks
  the film (26 films listed), one tap from Tonight plans at once with the URL updated, late-night "Try tomorrow".

## Step 6: plans that can be made here, and "changed since you planned"

- **Only plannable plans are offered** (checked in production on 2026-11-25: without MovieGlu, Dinner & a movie came back
  empty and offered "Try tomorrow", which couldn't help). `getPlannableIdeas(country)` leaves out templates with a
  required screening or event step when no provider covers that capability in the country (`GET /api/discovery/live-data`;
  screenings → showtimes, events → eventSearch); unknown coverage leaves the list as it is. The idea page still explains
  the idea. An empty answer shows its reason once and offers Try tomorrow only when another day could help (not for
  missing showtimes or events).
- **Re-checks without polling** (spec: no frequent SQL polling on the serverless database; reuse the notification path):
  - `PlaceCheck` (Plans) compares a saved step with the provider's live facts: Google's business status (closed for good /
    for now, `PlaceBusinessStatus`, `businessStatus` added to the field mask; Pro tier, so no price change) and whether
    the regular hours cover the step's local slot (same rule as the composer; unknown hours report nothing). Only
    upcoming timed steps; holiday hours aren't known, so the wording says "regular hours".
  - **Plan page** (owner only, never the shared view): `check` `{kind, message}` on each step, from the facts the page
    already fetches (no extra provider calls). The web shows it on the step with "Find another place" (the step's place
    search) and a "N stops need a look" line under Itinerary.
  - **Reminder email**: before sending, each place step is looked up once (up to 8; failures leave the email as it was)
    and problems become "Heads up: …" lines first, with "(check a stop)" in the subject. The Worker already reads the
    plan for the reminder, so no extra database wake-ups. The Worker needs `GooglePlaces__ApiKey` (`infra/worker.bicep`;
    applied by re-running `scripts/azure/add-worker.sh`).
  - **Not checked yet:** showtimes (saved movie steps keep the film, not MovieGlu's cinema id) and events.
- **Checked:** tests for the owner view (open, closed mid-step, a span past midnight, closed temporarily, unknown hours,
  shared view without checks) and the reminder email; locally with real Google data (AMF Lewisville Lanes: Saturday
  10:30 pm passes, open till midnight; Sunday 10:30 pm is flagged, closes 11 pm), plan page at 1440 and 390 px.

## Step 7: at-home movie night

- **Data:** Catalog's `ICatalogQueries.GetPopularAsync(PopularTitlesQuery)` (popular movies by language, genre, minimum
  rating; summaries now carry `RuntimeMinutes`) and Availability's new `IWatchOptions.GetWatchOptionsAsync(ids, country)`
  (the TMDB/JustWatch feed through the existing daily re-check; at most 20 titles a call).
- **Composer** (`ExperienceComposer.AtHome.cs`): the film is the one asked for (`titleId`) or popular films in the viewer's
  language first, then English (`language`, sent by the web from the location cookie; optional `genre`; TMDB rating ≥ 6.5;
  up to 8 per language, 12 in all). Only films the feed lists in the country; included (subscription, free, with ads)
  before rent/buy; shorter than the film step's minimum (80 min) left out (specials); a service's "… Channel" copy dropped
  when the service itself is listed. Up to 3 candidates (one film each): Snacks (20 min, at home) then the film for its
  runtime (template default, labelled, when unknown). No travel, no weather, no prices (the feed has none; rent-only films
  are Partial with a warning). Evidence: "JustWatch via TMDB" with the check time and the feed's page. A film that isn't
  streaming in the country says so; nothing found → idea only with `missing: ["streaming"]`.
- **Web:** at-home templates join the one-tap rows (Stay in, Movie night, …); the planner offers Genre (catalog genres) and,
  from a link, the film ("Popular films streaming" to switch back); the film step shows poster, year, runtime, TMDB rating,
  the services grouped Stream / Free / Free with ads / Rent / Buy with logos, and "Where to watch ↗". Saving hands the film
  to the builder as a movie step (catalog title, poster) after a Snacks step. A movie page's third card is "Watch it at
  home" (planned with that film).
- **Checked:** test (included before rent-only, runtime timing, language reason, a film not streaming here, an empty
  genre, a bad language); locally with real data in Lewisville (Project Hail Mary on Prime Video and others, a comedy
  pick on Netflix, builder hand-off, 390 px).

## Step 8: your streaming services

- **Saved** in Users preferences (`users.Preferences.StreamingServices`, migration `AddStreamingServices`): the feed's
  provider ids (TMDB's, e.g. "8" Netflix), up to 30. `PUT /api/users/me/preferences` without `streamingServices` keeps
  what's saved (forms that don't show it); an empty list clears it. `UserPreferencesSnapshot.StreamingServices` for other
  modules; `maxStreamingServices` in the options.
- **Preferences page and onboarding:** "Streaming services you have", one chip per service the feed lists in the
  viewer's country (subscription, free or with ads, from `GET /api/availability/providers`), up to 10. A chip carries
  the service's ids with its plans and store copies ("Netflix" = Netflix + Netflix Standard with Ads; "HBO Max" + HBO Max
  Amazon Channel), so any of them counts.
- **Night in:** signed in, films included on your services come first, then other included ones, then rent/buy; your
  services lead each film's list and are marked "yours" (`StreamingOffer.Yours`); the reason says "On your Netflix".
- **Limit:** the film pool is still the popular films for the language (and genre); films on your services outside it
  aren't searched for.
- **Checked:** composer test (a viewer with Netflix gets the Netflix film first, marked yours), database test (save, kept
  by forms that don't send it, clear, bad id), browser (pick Disney Plus and Netflix, saved after reload, a comedy night in
  shows Netflix "· yours").

## Next steps
6. Later: weather (NWS), live-event specials, optional AI naming and ranking.
