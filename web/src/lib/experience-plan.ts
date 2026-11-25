/**
 * Turning a generated itinerary (POST /api/discovery/generate) into a Plan Builder draft, and the small formatters the
 * itinerary view shares. Pure functions, so they run the same in the browser and in tests.
 */
import type { Schemas } from "@/lib/api/client";
import { emptyDraft, type BuilderDraft, type BuilderItem, newKey } from "@/lib/plan-builder";

type GenerateResponse = Schemas["GenerateResponse"];
type ExperienceCandidate = Schemas["ExperienceCandidate"];
type CandidateStep = Schemas["CandidateStep"];
type PlanLeg = Schemas["PlanLeg"];

/** Where the itinerary page leaves a draft for /plans/new?handoff=1 to pick up (read once, then removed). */
export const handoffKey = "scoutzo-plan-handoff";

const foodWords = /restaurant|dinner|lunch|brunch|breakfast|food|dessert|caf[eé]|coffee|bakery|ice cream|bar\b|pub|diner|pizza|grill/i;

/** Google place ids only (per Google's terms); other providers' venue ids ("MovieGlu:123") aren't places we can look up. */
function isGooglePlaceId(id: string) {
  return /^[A-Za-z0-9_-]{10,}$/.test(id);
}

function minutesBetween(start: string, end: string): number | null {
  const a = Date.parse(`${start}:00Z`);
  const b = Date.parse(`${end}:00Z`);
  return Number.isFinite(a) && Number.isFinite(b) && b > a ? Math.round((b - a) / 60000) : null;
}

/** "18:30" from "2026-11-24T18:30". */
export function timePart(local: string | null | undefined): string | null {
  return local && local.length >= 16 ? local.slice(11, 16) : null;
}

export function datePart(local: string | null | undefined): string | null {
  return local && local.length >= 10 ? local.slice(0, 10) : null;
}

/** "18:30" → "6:30 PM". */
export function clock(hhmm: string | null): string {
  if (!hhmm) return "";
  const [h, m] = hhmm.split(":").map(Number);
  return `${h % 12 === 0 ? 12 : h % 12}:${String(m).padStart(2, "0")} ${h < 12 ? "AM" : "PM"}`;
}

export function distance(meters: number, unit: string): string {
  if (unit === "miles") {
    const miles = meters / 1609.344;
    return miles < 0.1 ? `${Math.round(meters * 3.281)} ft` : `${miles < 10 ? miles.toFixed(1) : Math.round(miles)} mi`;
  }
  return meters < 1000 ? `${Math.round(meters / 10) * 10} m` : `${(meters / 1000).toFixed(meters < 10000 ? 1 : 0)} km`;
}

/** Celsius from the API; Fahrenheit in the US. */
export function temperature(c: number, country: string): string {
  return country === "US" ? `${Math.round((c * 9) / 5 + 32)}°F` : `${Math.round(c)}°C`;
}

export function legText(leg: PlanLeg, unit: string): string {
  const how = leg.mode === "walk" ? "walk" : leg.mode === "scooter" ? "ride" : "drive";
  return `${leg.minutes} min ${how} · ${distance(leg.distanceMeters, unit)}`;
}

/** Who worked the leg out: "HERE, with traffic" or a labelled estimate. */
export function legSource(leg: PlanLeg): string {
  if (leg.source === "estimate") return "Estimate from distance";
  return `${leg.source}${leg.trafficAware ? ", with traffic" : ""}`;
}

function stepItem(step: CandidateStep, leg: PlanLeg | undefined, unit: string, planDate: string | null): BuilderItem {
  const start = timePart(step.start);
  const end = timePart(step.end);
  const day = datePart(step.start);
  const notes: string[] = [];
  if (leg) notes.push(`${legText(leg, unit)} from the previous stop (${legSource(leg)}).`);

  const base: BuilderItem = {
    key: newKey(),
    id: null,
    kind: "custom",
    title: step.label,
    time: planDate ? start : null,
    end: planDate ? end : null,
    day: planDate && day && day !== planDate ? day : null,
    place: null,
    refId: null,
    image: null,
    cost: null,
    costBasis: "perPerson",
    quantity: null,
    duration: step.start && step.end ? minutesBetween(step.start, step.end) : null,
    notes: "",
  };

  if (step.kind === "screening") {
    const s = step.screening;
    if (s) {
      notes.unshift(
        `${s.format} at ${step.place?.name ?? "the cinema"}, ${clock(s.start)}. Showtime from ${step.evidence[0]?.provider ?? "the provider"}; book on their site.`,
      );
    }
    const cinema = step.place && isGooglePlaceId(step.place.externalId) ? { placeId: step.place.externalId, name: step.place.name, kind: "activity" as const } : null;
    return {
      ...base,
      kind: "movie",
      // A catalog title becomes a movie step; a film we don't have stays a named step.
      refId: s?.titleId ?? null,
      title: s?.title ?? step.label,
      place: cinema,
      notes: notes.join(" "),
    };
  }

  if (step.kind === "streaming" && step.streaming) {
    const f = step.streaming;
    const included = f.offers.filter((o) => o.access === "subscription" || o.access === "free" || o.access === "ads").map((o) => o.provider);
    const where = included.length > 0 ? `Streaming on ${[...new Set(included)].slice(0, 3).join(", ")}` : `To rent or buy on ${[...new Set(f.offers.map((o) => o.provider))].slice(0, 3).join(", ")}`;
    notes.unshift(`${where} (${step.evidence[0]?.provider ?? "the availability feed"}).`);
    return { ...base, kind: "movie", refId: f.titleId, title: f.title, image: f.posterPath ? { type: "poster", value: f.posterPath } : null, notes: notes.join(" ") };
  }

  if (step.place && isGooglePlaceId(step.place.externalId)) {
    // The template's step decides ("Activity" at a bowling alley that Google files as a restaurant stays an activity).
    const food = foodWords.test(`${step.key} ${step.label}`);
    return {
      ...base,
      kind: food ? "restaurant" : "activity",
      place: { placeId: step.place.externalId, name: step.place.name, kind: food ? "restaurant" : "activity" },
      notes: notes.join(" "),
    };
  }
  return { ...base, notes: notes.join(" ") };
}

/**
 * A Plan Builder draft from one candidate: its included steps in order, with times when it has them, places as Google
 * place id + name only, travel noted on the step it leads to. Costs stay unknown (nothing is published), never zero.
 */
export function candidateToDraft(
  response: GenerateResponse,
  candidate: ExperienceCandidate,
  choices: { people: number; budget: number | null; date: string | null; clientDraftId?: string },
): BuilderDraft {
  const date = datePart(candidate.start) ?? choices.date ?? "";
  const unit = response.context.distanceUnit;
  const legs = new Map(candidate.legs.map((l) => [l.to, l]));
  const items = candidate.steps.filter((s) => s.included).map((s) => stepItem(s, legs.get(s.key), unit, date || null));
  const draft = emptyDraft();
  return {
    ...draft,
    clientDraftId: choices.clientDraftId ?? draft.clientDraftId,
    name: response.templateName,
    date,
    time: date ? (timePart(candidate.start) ?? "") : "",
    endTime: date && candidate.start ? (timePart(candidate.end) ?? "") : "",
    people: choices.people,
    budget: choices.budget === null ? "" : String(choices.budget),
    area: response.context.city ?? "",
    notes: candidate.status === "ideaOnly" ? "Idea only: times weren't available when this was planned." : "",
    items,
  };
}

type StepAlternative = Schemas["StepAlternative"];

/** The plan's timed stops other than `stepKey`, plus that step's current slot, as the replace endpoint wants them. */
export function stopsFor(candidate: ExperienceCandidate) {
  const stops = candidate.steps
    .filter((s) => s.included && s.start && s.end && s.place?.latitude != null && s.place?.longitude != null)
    .map((s) => ({
      key: s.key,
      start: s.start!,
      end: s.end!,
      placeId: s.place!.externalId,
      latitude: s.place!.latitude!,
      longitude: s.place!.longitude!,
    }));
  // Every included stop must be usable, or a locked stop's timing would be ignored.
  return stops.length === candidate.steps.filter((s) => s.included).length ? stops : null;
}

/**
 * The candidate with one step swapped for an alternative: that step and its legs in and out replaced, everything else as
 * it was (locked), times and length recomputed, the old venue's reasons and warnings dropped and the new one's added.
 */
export function applyAlternative(candidate: ExperienceCandidate, alternative: StepAlternative): ExperienceCandidate {
  const key = alternative.step.key;
  const old = candidate.steps.find((s) => s.key === key);
  const oldName = old?.included ? old.place?.name : undefined;
  const steps = candidate.steps.map((s) => (s.key === key ? { ...alternative.step, included: true } : s));
  const position = new Map(steps.map((s, i) => [s.key, i]));
  const legs = [
    ...candidate.legs.filter((l) => l.from !== key && l.to !== key),
    ...[alternative.legIn, alternative.legOut].filter((l): l is PlanLeg => !!l),
  ].sort((a, b) => (position.get(a.to) ?? 0) - (position.get(b.to) ?? 0));
  const timed = steps.filter((s) => s.included && s.start && s.end);
  const start = timed[0]?.start ?? null;
  const end = timed.at(-1)?.end ?? null;
  const keep = (text: string) => !oldName || !text.includes(oldName);
  const warnings = [...new Set([...candidate.warnings.filter(keep), ...alternative.warnings])];
  return {
    ...candidate,
    steps,
    legs,
    start,
    end,
    durationMinutes: start && end ? minutesBetween(start, end) : null,
    reasons: [...new Set([...candidate.reasons.filter(keep), ...alternative.reasons])],
    warnings,
    status: candidate.status === "ideaOnly" ? "ideaOnly" : warnings.length > 0 ? "partial" : "ready",
  };
}
