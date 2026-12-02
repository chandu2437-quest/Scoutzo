# Experience Discovery & Planning Platform: plan v3 (merged with the existing codebase)

Source: *Experience Platform Updated Development Plan v3* (20 November 2026). It replaces the v1 coding context
(still in git history). This file keeps the v3 spec and adds **how it maps onto what is already built** in this repo,
so it can be implemented without starting a separate solution.

> Brand: **Scoutzo** (`scoutzo.app`), chosen 2026-11-21; code, projects and namespaces use `Scoutzo`.

---

## 1. Vision

A website-first, **selection-first** companion for planning free time: after-work evenings, weekends, movie nights,
dates, stay-at-home activities, vacations and future occasions. **The core product is a reusable Plan**, not a movie,
restaurant or trip listing. Users discover ideas, compare real options, save them, schedule them, share them and get
reminders. Value proposition: **"Make your free time count."** It is a discovery and planning layer, not a ticket
seller or travel agency.

## 2. Experience principles and homepage

- No mandatory search box, chatbot, registration or questionnaire on the homepage.
- First interaction: **one tap** on an occasion card: Tonight (v3: "After Work"), Weekend, Vacation, Movie Night, Date Night, Stay In, Surprise Me.
- Show candidate experiences **immediately** after the tap; optional chips refine budget, distance, mood, group, time and interests.
- Use time zone and broad location when available; precise location only with consent, with manual city/ZIP selection.
- Returning users see **Continue Planning, Upcoming, Saved for Later** and personalised suggestions.
- Ask a follow-up only when essential (e.g. origin/destination and dates for real flight comparisons).
- Every recommendation has a clear **Save, Add to Plan, Compare or Provider link** action.

Journeys:
- **Tonight** (v3 "After work"): Tonight → cards (Dinner + Movie, Dessert + Walk, Street-food snack run, At-Home Movie, Activity + Food) → optional
  "with partner", "under $100", "20 minutes" → re-rank → choose → compare real options → set date/time → share → reminder.
- **Movie night:** At Home and Theatre shown side by side. At home: country-specific subscription/rent/buy offers with
  official links and freshness. Theatre: nearby cinemas, showtimes, verified prices, format, amenities, travel time,
  official ticket links, only when a provider supplies them. Otherwise say so and suggest alternatives.
- **Vacation:** inspiration → destination/dates/party when needed → driving vs flying (door-to-door) → licensed
  flight/car/hotel/attraction options → multi-day itinerary → share, save, reminders.

## 3. Scope by phase

| Phase | Included | Deferred |
|---|---|---|
| 1 (MVP) | Occasion cards; location fallback; seeded/real places; rule-based suggestions; save; plan with date/time; account; share link; email reminders | Live fares, comprehensive showtimes, checkout, AI agents |
| 2 | Movie metadata, regional OTT offers, theatre provider if licensed; place ratings/hours; route time; deep links; events | Full price coverage without provider contracts |
| 3 | Group voting; calendar export/sync; smarter AI itineraries; flight/car/hotel partners | Autonomous purchases |
| 4 | Subscriptions; affiliate attribution; trip optimisation; weekly personalised suggestions | Unvalidated premium tiers |

Note: the movie work already done (TMDB catalog, per-country release dates) is Phase 2 content that exists early;
it becomes the **Movie Night** occasion and the "movie" half of combinations like Dinner + Movie.

## 4. Architecture: how v3 maps onto this repo

v3 asks for a modular monolith with one database, module-owned schemas, a single API plus a **separate .NET Worker**,
and no microservices. That is what this repo already is, so **we keep the existing layout** (`src/Modules/<Name>`,
`src/Host`, `web/`) instead of v3's suggested `experience-platform/backend/...` folders.

| v3 module | In this repo | Status |
|---|---|---|
| Identity | `Users` | ✅ Identity, cookie auth, CSRF, rate limits, profile |
| Catalog (generic experiences) | `Experiences` module (schema `experiences`) | ✅ 34 seeded editorial ideas, occasions, browse/detail API |
| Movies | `Catalog` (titles) + `Releases` | ✅ real TMDB data, per-country theatrical/OTT dates |
| Offers & Availability | `Availability` (stub), generalised to offers for any experience | 🟡 stub only; needs a licensed OTT source |
| Places | `IPlacesProvider` in Ingestion; Google Places (New) adapter; `POST /api/discovery/places` | ✅ adapter + idea-page "Places near you" (distance, rating, reviews, cuisine, hours, highlights). Needs `GooglePlaces:ApiKey` |
| Travel | new `Travel` module (routes, flights, cars) | ⬜ Phase 2–3 |
| Discovery + Recommendations | `Discovery` (occasion → criteria → ranked candidates) | ✅ `POST /api/discovery/recommend` (Sprint 2) |
| Planning | `Plans` module (schema `plans`) | ✅ Sprint 3 |
| Collaboration | inside `Plans` first (participants, invite tokens), split out later if it grows | ⬜ Sprint 4 |
| Notifications | `Notifications` (reminders, email) | 🟡 transactional email via ZeptoMail (`IEmailSender`): sign-up confirmation, password reset, plan reminders (sent by the Worker; reminders live in `plans.PlanReminders`) |
| Provider Integrations | `Ingestion` (one folder per provider, typed adapters) | ✅ TMDB |
| Saved experiences | `Collections` | ✅ titles and experiences |
| Analytics | `Analytics` module (funnel events, outbound clicks) | ✅ first slice (2026-12-02): anonymous counts from a fixed vocabulary, in memory + one log line each, no database table; see AGENTS.md → Analytics |
| Billing | planned `Monetization` | ⬜ Phase 4 |
| — | `Watchlists` | removed (superseded by Collections) |

**Worker:** add `src/Host/Scoutzo.Worker` (a second host registering the same modules' background parts) in Sprint 4
for reminders, ETL and slow syncs. Reminders use durable SQL jobs (Hangfire on SQL Server, already the stack choice)
plus the per-module outbox, with idempotency keys, retry/backoff and a dead-letter state.

## 5. Discovery and recommendation pipeline

Input is an **occasion selection**, not necessarily text. Build a structured `DiscoveryCriteria` from the occasion,
the inferred local date/time, optional location and consented preferences. Deterministic rules for the common path;
AI only for free-text intent extraction and, later, richer itineraries.

1. Resolve occasion, time window and location; use safe defaults and **label assumptions** ("assuming this evening, near Hyderabad").
2. Query SQL Server for cached experiences, saved preferences and recent offers.
3. Fetch missing or time-sensitive data via adapters in parallel, with timeouts, rate limits and quotas.
4. Normalise ids, deduplicate, keep source URL, observed time, coverage and availability confidence.
5. Hard-filter closed/unavailable/over-budget/unreachable options **only where reliable data says so**.
6. Rank, then compose feasible multi-stop combinations (e.g. Dinner + Movie).
7. Return explanation (`matchReasons`), estimated cost, **verified vs estimated** status and actionable links.
8. Log anonymised funnel metrics; allow save or dismiss.

Score weights as implemented (`Discovery/Managers/Scoring.cs`, deterministic, tune with real engagement): interests 35,
occasion + local time of day 20, budget 15, time available 15, who it suits 10, similarity to saved ideas 5. Setting, who,
budget and time are must-haves when chosen. Travel time and quality join when places data exists. Missing data never counts
as a match and never produces a reason.

AI never invents real-world facts: availability, fares, showtimes, theatre amenities and booking claims come only
from an authorised provider (same rule as AGENTS.md §2).

## 6. Provider adapters

| Domain | Provider category | Key data / limitation |
|---|---|---|
| Movies | TMDB metadata | Titles, genres, images; not live ticket prices (✅ integrated) |
| OTT | Licensed regional streaming availability | Platform, subscription/rent/buy, links (Watchmode/JustWatch, licence TBD) |
| Theatres | Authorised showtime/ticket provider | Showtimes, format, amenities, prices only if the contract allows |
| Places | Licensed places/reviews API | Ratings, hours, location, photos, subject to licence |
| Travel time | Routing/maps API | Duration, distance, mode, timestamp |
| Flights | Flight shopping/affiliate API | Fare, dates, baggage, redirect, quote expiry |
| Cars | Rental-car affiliate/search | Pickup, drop-off, price, redirect |
| Events | Event discovery/ticket provider | Date, venue, official ticket link |
| Notifications | Email provider ZeptoMail (chosen 2026-11-21, `noreply@scoutzo.app`), web push later | Opt-in, delivery status, retries, time zones |

Every adapter returns normalised objects with `ProviderId, ExternalId, SourceUrl, RetrievedAtUtc, ValidUntilUtc?,
Currency, Region, AvailabilityStatus, RawProviderReference`. Mock adapters first, so the app works without keys.

## 7. Data model (v3) vs current tables

| Entity | Fields | Where / status |
|---|---|---|
| User / UserPreference | UserId, locale, time zone, home region, interests, consent | `users`: ScoutzoUser has FirstName, LastName, DisplayName, Country; ✅ Preferences (interests, cuisines, movie genres, languages). **Add** TimeZoneId, Locale, HomeRegion, consent flags |
| Experience | Id, Type, Title, Description, Location, CanonicalSource, Categories (+ v1: price range, currency, duration, lat/lng, IsPublished) | `experiences` ✅ (`Experiences` + `ExperienceTags` for occasion/category/good-for) |
| ProviderListing / Offer | ExperienceId, ProviderId, ExternalId, Price, Currency, AvailableFrom/To, RetrievedAt, BookingUrl, Terms | `availability` (generalise) ⬜ |
| SavedExperience / Collection | UserId, ExperienceId, CollectionId, CreatedAt | `collections` ✅ (`SavedItemType` Title/Experience) |
| Plan | Id, OwnerId, Occasion, Title, Start/End, TimeZoneId, Budget + Currency, Status, Visibility, RowVersion | `plans` ✅ (Visibility arrives with sharing in Sprint 4) |
| PlanItem | Id, PlanId, ExperienceId?, ItemType (experience/title/custom), CustomTitle, Start/End, Sequence, OfferSnapshot (JSON), EstimatedCost, Notes | `plans` ✅ local + UTC times, title snapshot (OfferSnapshot waits for offers) |
| PlanParticipant / Invite | PlanId, Invitee, Role (read/comment/edit), InviteTokenHash, ExpiresAt, RevokedAt, ResponseStatus | `plans` ⬜ |
| Reminder | PlanId, ItemId, RecipientId, TriggerAtUtc, Channel, Status, Attempts, IdempotencyKey | `plans.PlanReminders` ✅ (owner only; due time derived from the plan each run; delivery recorded per plan start) |
| ExperienceFeedback | UserId, ExperienceId, Rating, CompletedAt, OptionalReview | `plans` or `discovery` ⬜ |
| ProviderSync / OutboundClick | ProviderId, LastSync, Status; privacy-safe attribution | `ingestion` / `analytics` ⬜ |

Rules: instants in UTC plus an IANA time-zone id, and keep the local event date/time; plan items support catalog
experiences, movie titles **and** custom free-form items; snapshot the chosen offer at planning time but revalidate
before a booking redirect; concurrency tokens for collaborative edits; decimal money with ISO 4217 codes; ownership
or participant role checked on every plan query (another user's plan is a 404).

## 8. API (first iteration), with this repo's names

| v3 endpoint | Here | Notes |
|---|---|---|
| GET /api/occasions | ✅ `GET /api/experiences/occasions` (+ `GET /api/experiences/tags`) | Kept under the owning module's URL segment |
| POST /api/discovery/recommend | ✅ `POST /api/discovery/recommend` | Body below (budget is a cost level `maxCost`, time is `maxMinutes`; no distance until a places provider); anonymous allowed, personalised when signed in |
| GET /api/experiences/{id} | ✅ `GET /api/experiences/{id}`, `GET /api/experiences?occasion&category&setting&goodFor&country&q` | Detail with provenance; offers later |
| POST /api/saved-experiences | ✅ `POST /api/collections/{id}/items` `{ itemType: "experience", itemId }` | Keep the Collections API |
| GET /api/me/saved | ✅ `GET /api/collections`, `GET /api/collections/{id}` | |
| POST /api/plans, GET /api/plans/{id} | ✅ same (+ `GET /api/plans?view=upcoming\|drafts\|past`, `PATCH`/`DELETE /api/plans/{id}`) | |
| POST /api/plans/{id}/items, PATCH …/items/{itemId} | ✅ `POST`, `PUT …/items/{itemId}` (replaces the item's fields), `DELETE`, `POST …/items/reorder` (transactional) | |
| POST /api/plans/{id}/share | same (+ `DELETE` to revoke) | Hashed, expiring tokens; role per link |
| POST /api/plans/{id}/reminders | same | Opt-in only |
| GET /api/providers/{type}/offers | same | Verified offers only, with freshness |
| — | `GET /api/me/dashboard` | Continue Planning / Upcoming / Saved for Later for the homepage |

Example `recommend` body (the city is illustrative, never hard-coded):
`{"occasion":"after_work","date":"2026-11-20","timeZone":"America/Chicago","location":{"city":"Lewisville","region":"TX","country":"US"},"budget":{"max":100,"currency":"USD"},"partySize":2,"maxDriveMinutes":20,"interests":["food","movies"]}`

All personal endpoints: `.RequireAuthorization()`, `ICurrentUser.RequiredUserId`, CSRF header, ProblemDetails,
pagination, per-user limits (hook for the paid tier).

## 9. Saving, scheduling, sharing and reminders

- Plan lifecycle: Draft → Scheduled → Completed / Cancelled; editing keeps earlier choices.
- Calendar-style **My Plans** and **Saved for Later**; guests browse freely, sign-in is asked only when persisting (✅ already how Save works).
- Private invite links with read/comment/edit roles; tokens expire and can be revoked.
- Reminder worker: durable jobs, idempotency keys, retry/backoff, dead-letter; opted-in recipients only; email first.
- Handle time zones, DST, cancellations, changed dates and duplicate deliveries.
- Never claim a booking is confirmed because an item was saved or a link was clicked.

## 10. Monetization

Free discovery and basic saving/planning. Then contextual ads and compliant, clearly labelled affiliate links. A Plus
tier (AI itinerary optimisation, group planning, higher limits, ad-free) only after repeat usage and willingness to pay
are proven. Meter expensive AI/provider calls.

## 11. Non-functional guardrails

Fast first screen (precomputed occasion cards, cached suggestions, progressive provider data); per-provider timeouts,
circuit breakers and partial results (✅ `AddStandardResilienceHandler` on TMDB); secure cookies, CSRF, rate limits,
per-plan authorisation, secrets out of git, audit logs (✅ except audit logs); consent-based location, no stored
coordinates (✅ `scoutzo-location` cookie), data export/deletion (⬜); WCAG 2.2 AA; structured logs and tracing;
provider terms respected, no scraping; tests: scoring unit tests, EF/scheduling integration tests (Testcontainers ✅),
provider contract tests, one end-to-end happy path.

## 12. Roadmap, merged with what is done

| Sprint | v3 scope | Status here |
|---|---|---|
| 1 Foundation | Solution, Next.js shell, migrations, module contracts, seed catalog, Identity, CI, local SQL Server. *Accept: app starts locally, homepage shows occasion cards without login.* | ✅ Done (2026-11-20): occasion cards first on `/`, `/discover/[occasion]` (with chips), `/experiences/[id]`, saving ideas, `.github/workflows/ci.yml` |
| 2 Discovery | Occasion → criteria → ranked sample experiences; chips for budget/time/distance; location fallback; Places adapter interface. *Accept: Tonight shows meaningful results in one click, no typing.* | ✅ Done (2026-11-20): recommend API with reasons and assumptions, Budget/Time/With/Where/Into chips, browser time zone, `IPlacesProvider`. Distance waits for a places provider |
| 3 Planning | Save, Plan, PlanItem, My Plans, schedule/reorder, time zones. *Accept: Weekend → add two experiences → save Saturday date/time → reopen.* | ✅ Done (2026-11-20): verified by API tests and a browser run of exactly that flow |
| 4 Share + reminders | Private sharing, roles, worker reminder jobs, email, retries. *Accept: invitee sees the plan with the right permissions; opted-in user gets a reminder.* | 🟡 sharing, RSVP, reminders, Worker built; Azure hosting of the Worker to decide |
| 5+ Real content | Movie metadata ✅, streaming availability, theatres, routes, vacation providers. *Accept: movie night separates streaming vs cinema, verified links only, missing data shown honestly.* | 🟡 TMDB + release dates done early |

### Changes v3 makes to the earlier (v1) plan

- Occasions are now Tonight (renamed from After Work at the owner's request, code `tonight`), Weekend, Vacation, **Movie Night, Date Night**, Stay In, **Surprise Me** (Special Occasion dropped).
- **No preference wizard**: `/discover/[occasion]` shows results immediately with optional chips, not a question-by-question form.
- Plans gain Visibility, participants/invites, offer snapshots, custom items and concurrency tokens; Reminders are a first-class table.
- A separate Worker host is added for reminders and syncs.

### Homepage change this implies

Today the home page is movie-first (hero carousel + title rows). v3 makes it occasion-first: **occasion cards become
the first thing on the page**, returning users get Continue Planning / Upcoming / Saved for Later above them, and the
existing movie rows move under **Movie Night** (and stay lower on the home page as inspiration). Search stays in the
header as an optional tool, which v3 allows (it forbids only a *mandatory* search).

## 13. First vertical slice

Homepage **Tonight** → 3–5 suggested combinations → optional filter → **Dinner + Movie** → grounded candidates
(restaurant: mock Places adapter; movie: real "Now in theatres" from `Releases` for the viewer's country, or an
at-home title) → add both to a Plan → set date/time → save → My Plans → share link → reminder.

Build order for the slice:
1. `Experiences` module (via `scripts/new-module.sh`) with seeded experiences for US and IN cities + `GET /api/experiences`.
2. `GET /api/occasions` and `POST /api/discovery/recommend` (deterministic scoring, `matchReasons`, labelled assumptions); add `timeZone` to the location cookie.
3. Homepage occasion cards + `/discover/[occasion]` results with chips; Save works for experiences in Collections.
4. `Plans` module: CRUD, items (experience / title / custom), schedule, reorder; `/plans`, `/plans/[id]`.
5. Share links, then the Worker + email reminders.

## 14. Open decisions

- Brand: ✅ Scoutzo, domain `scoutzo.app` bought; trademark search/filing (India classes 9 and 41) still to do.
- First launch geography and languages: US first, or US + India together (the code supports both today).
- Licensing and commercial access for places, streaming, theatre and flight providers.
- Whether email reminders need registration or a magic link.
- Price points and subscription eligibility, after retention testing.
