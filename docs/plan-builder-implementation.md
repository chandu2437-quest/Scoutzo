# Plan Builder: implementation notes (spec v4)

Source: `Scoutzo_Plan_Builder_Implementation_v4.docx` (owner, 2026-11-22). This file records the P0-A audit (existing code
mapped to the spec), the gaps, the delivery slices and every deviation from the spec. Update it after each phase.

## Scope

| Spec part | Phase | Status |
|---|---|---|
| §1–13 Builder, My Plans, drafts, scheduling, API | P0 (builder, drafts, guest claim), P1 (templates, picker, estimates, schedule) | P0 done; P1 done (templates, estimates, validate / schedule, calendar export, picker paging) |
| §14–16 Sharing without an account | P0 (view-only share, copy / start new as guest, privacy, revoke) | Partly built |
| §17–22 AI planning | P2+ (not a release dependency) | Not started |
| §23–27 Collaboration: invitations, RSVP, proposals, polls, expenses | Later (needs its own review) | Not started |
| §28–29 Extensibility rules | Applied as constraints throughout | — |

## P0-A audit: existing → spec

### Data (schema `plans`)

| Spec | Exists today | Gap |
|---|---|---|
| Plan.Id, OwnerId, Status, Occasion, TimeZoneId, RowVersion, Created/Updated | `Plan` has all of them | — |
| Plan.Name nvarchar(120) | `Title` (120) | Name only; keep `Title` |
| Plan.LocalDate | `StartDate` / `EndDate` (DateOnly?) + `StartTime` / `EndTime` | — |
| Plan.PartySize 1–100 | Guests as names only (`GuestsJson`) | **Add `PartySize`** (int, default 1) |
| Plan.Budget decimal(19,4) + Currency | `BudgetAmount` + `Currency` | Check precision |
| Plan.Notes max 2000 | `Notes` | Check the limit |
| clientDraftId (idempotent create / guest claim) | none | **Add `ClientDraftId`**, unique per owner |
| PlanItem.Id, PlanId, Type, SortOrder | `PlanItem` with `Sequence`, `ItemType` (Experience / Title / Custom) | Type keys: add restaurant / movie / activity / custom as *kind*; keep `ItemType` |
| PlanItem.CatalogRef / ProviderRef | `ReferenceId` (catalog/idea) / `PlaceId` (Google) | — |
| PlanItem.DisplayName (+ snapshot) | `Title` + `PlaceName` + `PlaceKind` | — |
| PlanItem.LocalDate/LocalTime, StartUtc | `StartsAtLocal`, `StartsAtUtc`, `EndsAt*` | — |
| PlanItem.DurationMinutes | derived from end − start | **Add `DurationMinutes`** (placeholders have a duration, no time) |
| PlanItem.Cost + CostBasis + Quantity + Currency | `EstimatedCost` (flat) | **Add `CostBasis`** (perPerson / flat), `Quantity` |
| Placeholder item ("Dinner", venue pending) | Custom item with no place | Allowed already; UI shows "Choose venue" |
| PlanShare (token hash, scope, expiry, revoked) | `Plan.ShareToken` (128-bit, stored plain, no expiry) | **New `PlanShares` table**: hash at rest, expiry (default 30 days), revoke, visibility flags; migrate the existing tokens to hashes so current links keep working |
| PlanParticipant, PlanReminder | none | Later (collaboration / Sprint 4) |

### API (`/api/plans`)

| Spec | Exists | Gap |
|---|---|---|
| POST /api/plans (clientDraftId, 201 + ETag) | POST `/` | Idempotency key, ETag |
| GET /api/plans?status=&cursor= | GET `/` (lists by view) | Fine for now (≤100 plans) |
| GET /api/plans/{id} (aggregate, version, validation, estimates) | GET `/{id}` (aggregate, place facts, totals) | Add version + derived validation/estimates |
| PUT /api/plans/{id} atomic aggregate, If-Match → 412 | PATCH `/{id}` + per-item endpoints; repository already checks RowVersion | **Add PUT aggregate with If-Match**; keep the per-item endpoints (used by the current pages) |
| POST /{id}/validate, /{id}/schedule | none (status set by PATCH) | Done (P1-C) |
| POST /plans/import-draft (guest claim) | none (today the draft travels in the sign-in URL) | **Add**; replaces the URL hand-off |
| Shares: POST /plans/{id}/shares, DELETE …/shares/{shareId}, GET /shared-plans/{token}, POST /shared-plans/{token}/copy | POST/DELETE `/{id}/share`, GET `/api/shared/plans/{token}` | Move to the PlanShares table; add copy; no-store / noindex / no-referrer headers |
| Reorder atomically | POST `/{id}/items/reorder` | — |

### Web

| Spec component | Exists | Gap |
|---|---|---|
| `/plans/new` builder workspace (picker · timeline · summary) | `NewPlanForm` (name, date, time, typed suggestions) on `/plans` | **New `/plans/new`**; `/plans?new=1` redirects to it |
| PlanActivityPicker (Restaurants, Movies, Activities, Events, Saved, Custom) | `AddToItinerary` in `plan-places.tsx` (Restaurants, Activities, Movies, Ideas, Your own) | Reuse; add Saved; Events shows "Coming soon" (no events provider) |
| PlanTimeline / Item, Move up/down, undo remove | Plan page `StepRow`s, reorder endpoint | Builder needs reducer-based editing + Move up/down |
| PlanSummary (people, duration, known cost, budget, travel) | plan page header (time range, total) | New summary (known subtotal + unknown count) |
| Templates (date night, friends, stay in) | Experience `Steps` (dinner → movie, …) | Instantiate as placeholders (P1) |
| Guest local draft (IndexedDB/localStorage, 30 days) | none | **Add `usePlanDraft`** |
| My Plans tabs Upcoming / Drafts / Past / Shared, Continue planning | Upcoming / Drafts / Past / Saved | Drafts show missing selections + Resume |
| Shared page with "Make this plan mine" | `/p/[token]` with "Make your own plan" | Copy itinerary as a guest draft |
| Feature flag | Microsoft.FeatureManagement not installed | Add a `PlanBuilder` flag (server + web) |

## Deviations from the spec (proposed, need owner approval)

1. **Design tokens:** keep Scoutzo's current tokens (dark / light theme, amber accent). The spec's forest / lime / cream is
   marked "verify before adoption".
2. **Names:** keep `Title`, `Sequence`, `ItemType`, `EstimatedCost`, `StartDate` (spec: Name, SortOrder, Type, Cost,
   LocalDate). Same meaning, no data migration.
3. **Share tokens:** the spec asks for 256-bit tokens; existing links are 128-bit. New links get 256 bits; existing ones keep
   working (hashed in place).
4. **Events** picker category: no licensed events feed, so it's shown as "Coming soon" (never sample data).

## P0-B: done (2026-11-22, branch `plan-builder`)

- `/plans/new` (`components/plan-builder/builder.tsx`, `picker.tsx`; state in `lib/plan-builder.ts`): name, date, start,
  people, total budget, area; ≥1280px three columns (Add to plan · itinerary · sticky summary), 1024–1279 two columns,
  below that the editor with a picker sheet and a sticky "Review plan" footer → review sheet.
- Steps: placeholders ("+ Dinner", "+ Bowling", "Movie (choose later)") with "Choose a restaurant / place / movie →", real
  places (`PlacePicker`), movies (search, in cinemas, streaming), ideas, saved items, custom; Events = "Coming soon".
  ↑/↓ buttons (announced), inline editor (name, time, group cost, notes; Cancel discards), remove with an 8-second Undo.
- Summary: people · activities, duration (first to last start), known cost + unknown count, budget left "so far", travel
  "Not calculated", "Still to choose" list. Save draft / Save & schedule (needs a date and a step; focus goes to the date).
- Draft on this device (`localStorage`, 500 ms autosave, 30 days, place photos not stored); signed out, saving goes to sign-in
  and the draft is there on return. `/plans?new=1` → `/plans/new`; My plans "+ New plan" links there. The old New plan
  form and its typed suggestions are removed.
- API: `Plan.PartySize` (1–100, default 1; migration `PlanPartySize`) on create, update, summaries and shared plans.
- Saving uses the existing endpoints (create, add each step, then budget/status); a failure deletes the half-made plan.
- Checked: 1440×900 (preferences, itinerary and both save buttons without scrolling), 1024, 768, 390, 320 (no sideways
  scroll); reorder, edit, undo, reload recovery, choose a venue, save → plan page, signed-out save → sign-in → draft kept.

**Known gaps until P0-C:** a placeholder's kind isn't stored (a saved "Bowling" step comes back as a plain step); saving is
several calls, not one atomic PUT; no idempotency key (saving twice makes two plans); signing in still needs a second tap
on Save. There is no web unit-test runner yet, so the reducer is covered by the browser checks above.

## P0-C + edit view: done (2026-11-22)

- **API:** `POST /api/plans` takes the whole itinerary plus `clientDraftId` (unique per owner): a repeat returns the same
  plan with 200 instead of 201 (retries, the import after sign-in). `PUT /api/plans/{id}` saves fields + the full
  itinerary in one transaction; `If-Match` with the plan's version (ETag; also `version` in the body) is required: 428
  without it, 412 when the plan changed since. Items keep their id when they still point at the same thing; left-out items
  are removed. Each step stores `StepKind` (restaurant / activity / movie / idea / custom), so placeholders keep their kind;
  older steps get one derived from their type and place. Migration `PlanBuilderDraftsAndStepKinds` (additive).
- **Web:** `/plans/{id}/edit` opens a saved plan in the builder ("Edit plan", "Unsaved changes (kept on this device)" /
  "All changes saved", Save changes, Save & schedule for drafts, Discard changes). Unsaved edits are kept per plan and
  restored only for the same version. A 412 shows "changed somewhere else" with Load latest / Save mine over it; nothing is
  overwritten silently. The plan page has an Edit plan button and the same summary panel beside the itinerary; draft cards
  on My plans open the editor ("Draft · Continue →"). The builder also edits the plan's end time, notes and each step's end.
- **Guest claim:** signed out, Save goes to sign-in with `next=/plans/new?import=1`; back in, the draft on this device is
  saved once (same `clientDraftId`, so a repeat lands on the same plan) and the local copy is cleared.
- Checked: API tests (idempotent create, 428/412, reorder/remove/add with kept ids, step kinds, other users → 404); browser:
  edit + save, conflict between two editors, import twice → one plan.

**Deviations:** no separate `POST /plans/import-draft` (the idempotent create covers it); no `CostBasis` / `Quantity` /
`DurationMinutes` yet (P1 estimates); guests, sharing and status changes other than scheduling stay on the plan page.

## P0-D: done (2026-11-22): sharing v2 and guest copy

- **Share links** live in `plans.PlanShares` (migration `PlanSharesHashed`): only a SHA-256 hash of each token is stored;
  new tokens are 256 bits (43 characters); expiry 7 days, 30 days (default) or none; one working link per plan (a new
  link revokes the old); `ShowCosts` lets friends see estimated costs and the budget. The migration hashes existing
  128-bit links into the table and clears the plain-text column, so links already sent keep working.
- **API:** `POST /api/plans/{id}/share` `{expiry, showCosts}` → `{token, expiresAt, showCosts}` (the token only here);
  `DELETE …/share` revokes; plan details carry `sharing` (created, expires, costs) but never the token.
  `GET /api/shared/plans/{token}`: unknown, revoked and expired are the same 404; `Cache-Control: private, no-store`,
  `X-Robots-Tag: noindex`; rate limited (Places policy: it triggers live place lookups); adds step kinds, `updatedAt`,
  `expiresAt`, and costs/budget only when shown.
- **Web:** Share dialog (expiry, show costs, Create link; then Send / Copy / WhatsApp / Preview, New link, Stop sharing).
  The link is remembered only on the device that made it; elsewhere the dialog explains why and offers a new link.
  `/p/{token}` headers: `Referrer-Policy: no-referrer`, `Cache-Control: no-store`, `X-Robots-Tag: noindex`. Shared page:
  "Shared plan · View only", costs when shown, Last updated, "Like this plan?" with **Make this plan mine** (sticky on
  phones) and Start a new plan; dead links: "This link is no longer available. Ask your friend for a new link."
- **Make this plan mine:** `/plans/new?from={token}` builds an independent draft from what the link shows (`fromShared`:
  no notes, guests or ids; new draft id), asks to keep or clear the date, and never replaces a draft in progress without
  asking ("Use the copy" / "Keep my earlier plan"). Works signed out; saving follows the usual sign-in + import.

**Deviations:** no `POST /shared-plans/{token}/copy` (the copy is built from the public view, which is already
sanitized); no feature flag (the old New plan form was removed in P0-B, so there is nothing to fall back to; rollback is
redeploying the previous version, and the migrations only add).

## RSVP (spec §23–24, P0 part): done (2026-11-22)

- **Data:** `plans.PlanInvitations` (one per guest name: label, personal link hash, status pending/going/maybe/declined,
  the name they answered with, extras requested/approved, a note for the organizer) and `plans.PlanRsvpSettings` (extras
  on/off, max 0–5, capacity incl. the organizer, approval, deadline as local time + UTC, a version). Migration
  `PlanInvitationsAndRsvp`. The plan's guest list stays the organizer's list; invitations follow it (created on demand,
  so existing names need no data migration).
- **Rules:** confirmed = organizer + going + approved extras; maybe and requested extras never count. Every answer or
  approval saves against the settings' version and retries, so two guests can't take the last spot (tested with six at
  once). Capacity can't be set below the confirmed count (no silent evictions). Declining clears extras. After the
  deadline answers are locked.
- **API:** `GET /api/plans/{id}/people`, `POST …/invitations` (returns the link token once), `POST …/invitations/{id}/link`
  (new link, old one stops), `DELETE …/invitations/{id}`, `POST …/invitations/{id}/extras {approve}`,
  `PUT …/rsvp-settings`; guests: `GET /api/invites/{token}`, `PUT /api/invites/{token}/rsvp` (no account; no-store,
  noindex; rate limited). Public share links now show counts (going / maybe), never guest names.
- **Web:** plan page "Guests & RSVP" (headcount, invite by name, Copy link / WhatsApp per guest, approve extras, remove,
  settings) and a header line "3 going · 1 maybe · 1 waiting"; the summary uses the confirmed count. `/i/{token}`: the
  guest's page (Going / Maybe / Can't make it, name, Just me / +1…, private note, Edit response, closed/full states).

**Deviations:** invites are links the organizer sends (no email / contacts stored, no notifications yet: Sprint 4); the
personal link is read on each visit rather than exchanged for a guest session; proposals, polls and expenses (§25–27)
are not built.

## P1-A: templates (2026-11-22, branch `plan-builder-p1`)

- `lib/plan-templates.ts`: three editorial templates from the spec (Date night: Dinner → Movie → Dessert, for 2; Friends'
  day out: Activity → Meal; Stay in: Food → Something to stream → Games) plus every idea with two or more `Steps` from the
  Experiences module ("Dinner and a movie", "Activity, then food", …; step kind from its place search). Choosing one adds
  editable placeholders, never venues, showtimes or prices. With a date and start time, steps get suggested start times
  one after another from the editorial minutes (stopping at midnight); otherwise no times.
- Builder: an empty itinerary offers the three templates and "More templates"; with steps, "Templates" opens a dialog that
  asks **Add after your steps** (default, focused) / **Replace your N steps** / Cancel (AT-03: Cancel and Escape change
  nothing). Replace has an 8-second Undo that restores the whole earlier draft. A template names an unnamed plan and sets
  2 people for Date night only while the plan is for 1.
- Checked: empty state at 1440 and 390 (no sideways scroll), append / replace / undo / cancel, suggested times
  (18:30 → 20:00 → 22:30).

**Deviation:** "complementary recommendations" (suggest a venue near the anchor) are not in this slice; the place pickers
already search near the plan's area.

## P1-B: estimates (2026-11-22)

- **Data:** `PlanItems.CostBasis` (null = for the group, `perPerson`), `Quantity` (people a per-person cost is for; null =
  the plan's party size), `DurationMinutes` (1–1440). Migration `PlanItemEstimates` (additive, check constraints).
  `EstimatedCost` stays the amount as entered; the group cost is derived (`PlanItemRecord.GroupCost`), so per-person
  costs follow party-size changes.
- **API:** `costBasis`, `quantity`, `durationMinutes` on the builder's create / PUT items and on the plan page's item PUT
  (which sends them back unchanged, since that endpoint clears what isn't sent); item views add them plus `groupCost`;
  `estimatedTotal` sums group costs; the plan's total time runs to the last step's end (`endsAt`, else start + duration);
  shared links show the group cost (when costs are shown) and the duration. 400 for a bad basis, quantity or duration.
- **Builder:** each step has "Takes about" (Not sure, 30 min … 8 h; templates fill in their estimate) and a cost "for the
  group" or "per person × N people" (N defaults to the plan's people; the editor shows the group total). Cards show
  "~1 h 30 min · ~₹600 (₹300 × 2)". The summary (one `SummaryFacts` for the builder and the plan page) shows **Total
  time** (first start to last end, gaps included; "to the last start" when the last length is unknown), **Activity time**
  (known durations + "N not estimated"), known cost + unknown count, budget left so far, travel "Not calculated".
- **Overlaps (AT-07):** consecutive timed steps where the next starts before this one ends: the card says "Starts 30 min
  before “Dinner” ends" with **Start at 7:30 pm** (keeps an end-timed step's length); the summary lists them under Timing.
  Nothing moves until the person presses it.
- Checked: API test (AT-06: 2 × 30 per person + 15 flat + unknown → 75 known; party size 4 → 135; plan-page edit keeps the
  estimates; shared view; bad values → 400); browser at 1440 and 390 (template durations, per-person cost, overlap and its
  fix, save → plan page summary).

**Deviation:** travel between stops is still "Not calculated" in the builder and isn't added to overlap checks (no route
estimates there yet; unknown travel is never treated as zero).

## P1-C: validate and schedule (2026-11-22)

- **Validation** (`Managers/PlanValidator.cs`, pure and deterministic; never stored): **errors** block scheduling (`noDate`,
  `noItems`, `finished` for done/cancelled plans); **warnings** need acknowledging (`unchosen` restaurant / activity / movie
  steps without a place, `untimed`, `unknownCost`, `overBudget` on known costs, `travel` with 2+ places, `overlap:{itemId}`
  with the suggested start, `past`); **ambiguous times** (a step's start or end that happens twice when clocks go back) need a
  choice. Each warning has a `key`; `ready` = no errors. Plan details (`GET`, `PUT`, create) carry `validation`.
- **API:** `POST /api/plans/{id}/validate` (read-only; with a PUT-shaped body it checks those proposed edits without
  saving). `POST /api/plans/{id}/schedule` with `If-Match` and `{acknowledgedWarnings: [key], timeChoices: [{itemId, field,
  choice: earlier|later}]}`: schedules only when nothing blocks it, every current warning key is acknowledged and every
  ambiguous time has a choice; otherwise **422 with the current validation** and nothing changes. 412 stale, 428 without
  If-Match; an already scheduled plan returns 200 (safe to retry).
- **DST:** non-existent times were already rejected. An ambiguous time used to resolve silently to standard time; now the
  choice made when scheduling is stored as the UTC instant and **kept by later saves** while the step's local time is
  unchanged (`PlanTime.ToUtc(keep:)`).
- **Web:** `PlanScheduleDialog` (`components/plan-schedule-dialog.tsx`), opened from the plan's ⋯ menu ("Schedule it…") and
  by the builder's **Save & schedule** (which now saves as a draft first, then asks). It lists blocking errors with the fix
  (**Pick a date** opens "Set date, time & place" and focuses the date: AT-08), radio choices for ambiguous times
  ("1:30 am, the first time (before the clocks go back, UTC−4)"), warnings with a required "I've read these. Schedule it
  anyway." checkbox, the known cost, and "Scheduling isn't booking". A 422 refreshes the list and clears the checkbox; a
  stale version reloads it. Closing leaves the plan a saved draft.
- Checked: API tests (AT-08 no date → 422 `noDate`; overlap / unchosen / unknown-cost keys; proposed edits checked without
  saving; partial acknowledgement → 422; stale → 412; retry → 200; another user → 404; New York 1:30 am on 7 Nov 2027 →
  choice required, `earlier` = 05:30Z, kept after a PUT); browser at 1440 and 390 (warnings + acknowledge → scheduled;
  undated → Pick a date focuses the date; DST choice; builder Save & schedule → dialog → scheduled).

**Deviations:** reminders aren't scheduled (Sprint 4 Worker), so "transactional status/reminders" is status only; the schedule
call confirms the saved date, time and zone instead of taking them in its body (the builder saves first); "closed venue" isn't
checked (we have no opening hours for a future date, only "open now"); `PATCH` / `PUT` `status: scheduled` still work for
older clients (date and a step required) but the web only schedules through the dialog.

## P1-D: calendar export and picker paging (2026-11-22)

- **Calendar export** is built by the API (`Managers/PlanCalendar.cs`, RFC 5545: escaping, 75-octet line folding):
  `GET /api/plans/{id}/calendar` (owner; step notes included; 400 without a date) and `GET /api/shared/plans/{token}/calendar`
  (anyone with the link; no notes; event UIDs are one-way hashes, so no internal ids; noindex, no-store; 404 for unknown,
  revoked or expired links). One event per timed step at its UTC instants, ending at its end time or estimated duration;
  with neither, no end is invented ("Length not set."). Location = the place name, URL = its map link, STATUS from the plan
  (draft → tentative, scheduled → confirmed, cancelled). A dated plan without timed steps is one event (its start/end time,
  else all day). Stable UIDs, so re-importing updates the events. The web downloads through Next routes
  `/plans/{id}/calendar` and `/p/{token}/calendar` (the browser only talks to Next). Offered on the plan page, the shared
  page, the schedule dialog's new **Scheduled ✓** step, and the builder when editing a saved plan with nothing unsaved (an
  unsaved draft has no UTC times yet). Replaces the old browser-built file, which gave every step a made-up 1-hour length.
- **Picker paging:** movie search pages from the catalog (12 per page, **Show more**, duplicates dropped); debounced 300 ms,
  and each request is numbered so a slower older answer never replaces a newer one (server actions can't be aborted, so
  stale answers are dropped instead). Ideas (now all, not the first 24) and Saved items show 12 at a time with **Show more
  (N)** and a **Filter these** box over what's loaded. Places show 10 of the search's results, then the rest of the same
  results (no new search).
- Fixed: the builder's template cards made `/plans/new` 425px wide on phones (long notes in an auto-sized grid column), so
  phones zoomed out and the picker's buttons were clipped; the grid now uses a shrinkable column.
- Checked: API test (durations / end times / no invented end / notes / escaping and folding / all-day / 400 undated /
  shared without notes or ids / 404s); `.ics` downloads through both Next routes; browser at 1440 and 390 (movie paging
  12 → 24, ideas Show more + filter, schedule → Scheduled ✓ → calendar link, builder edit link, page width 390).

**Deviations:** place search stays on explicit Search (Enter / button) rather than search-as-you-type, because each Google
search is billed (AGENTS.md cost rules); paging places means showing the rest of one search's results, not fetching more
pages. Browse lists without a query (recent cinema / new on streaming) stay at 8 each.

## Delivery slices (each a small reviewable commit, screenshots at 1440×900 and 390×844)

- **P0-B** Builder shell `/plans/new` (picker · timeline · summary; mobile editor + picker sheet + review), `usePlanBuilder`
  reducer, item editor, add / remove (undo) / Move up/down. Exit: AT-02, AT-12.
- **P0-C** Additive migration (PartySize, ClientDraftId, DurationMinutes, CostBasis, Quantity, PlanShares), PUT aggregate with
  If-Match / 412, guest local draft + `import-draft` (idempotent). Exit: AT-01, AT-04, AT-05, AT-13.
- **P0-D** Entry points (Add to plan → builder, `/plans?new=1` redirect), My Plans draft resume, sharing v2 (expiry, revoke,
  copy as guest), feature flag. Exit: sharing acceptance gates in §16.
- **P1** (after review): templates, estimates, validate / schedule, calendar export, picker search with paging.
