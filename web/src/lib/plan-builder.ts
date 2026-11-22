/**
 * Plan Builder state (spec v4 §5–8): the draft being edited at /plans/new, its reducer and the summary estimates.
 * Pure functions only, so they run the same in the browser and in tests.
 */

export type ItemKind = "restaurant" | "activity" | "movie" | "idea" | "custom";

/** A step in the draft. A placeholder has no `place` / `refId` yet ("Dinner · Choose restaurant"). */
export type BuilderItem = {
  /** Stable client id for this editing session. */
  key: string;
  /** The saved step's id (edit mode); null for steps added since. */
  id: string | null;
  kind: ItemKind;
  title: string;
  /** Local start time "HH:mm"; kept only when the plan has a date. */
  time: string | null;
  /** Local end time "HH:mm" (after the start; earlier means the next day). */
  end: string | null;
  /** The step's date when it isn't the plan's first day (multi-day plans saved elsewhere); null = the plan's date. */
  day: string | null;
  /** A real place from the places provider (id + name only, per Google's terms). */
  place: {
    placeId: string;
    name: string;
    kind: "restaurant" | "activity";
  } | null;
  /** A catalog title (movie / series) or an editorial idea. */
  refId: string | null;
  /** Thumbnail: a TMDB poster path, a Google photo name or an idea photo URL. */
  image: { type: "poster" | "place" | "url"; value: string } | null;
  /** Estimated cost for the whole group; null = unknown (never zero by default). */
  cost: number | null;
  notes: string;
};

export type BuilderDraft = {
  version: 1;
  /** Idempotency key for creating this draft (POST /api/plans): retries and the import after sign-in make one plan. */
  clientDraftId: string;
  /** Edit mode: the plan being edited and the version it was opened at (If-Match). */
  planId: string | null;
  etag: string | null;
  /** The saved plan's status (edit mode), e.g. "draft" or "scheduled". */
  status: string;
  /** Last day for multi-day plans ("" = same as the date). */
  endDate: string;
  /** "HH:mm" or "". */
  endTime: string;
  notes: string;
  name: string;
  /** "YYYY-MM-DD" or "". */
  date: string;
  /** "HH:mm" or "". */
  time: string;
  people: number;
  /** Total budget as typed ("" = none). */
  budget: string;
  area: string;
  items: BuilderItem[];
  updatedAt: number;
};

export const MaxItems = 30;
export const MaxPeople = 100;

export function emptyDraft(): BuilderDraft {
  return {
    version: 1,
    clientDraftId: newKey(),
    planId: null,
    etag: null,
    status: "draft",
    endDate: "",
    endTime: "",
    notes: "",
    name: "",
    date: "",
    time: "",
    people: 1,
    budget: "",
    area: "",
    items: [],
    updatedAt: Date.now(),
  };
}

export type BuilderAction =
  | {
      type: "set";
      field: "name" | "date" | "time" | "endTime" | "budget" | "area" | "notes";
      value: string;
    }
  | { type: "people"; value: number }
  | { type: "add"; item: BuilderItem; after?: string | null }
  | { type: "update"; key: string; patch: Partial<Omit<BuilderItem, "key">> }
  | { type: "remove"; key: string }
  | { type: "restore"; item: BuilderItem; index: number }
  | { type: "move"; key: string; by: -1 | 1 }
  | { type: "load"; draft: BuilderDraft }
  | {
      /** A template's placeholders: added after the steps (the default) or in place of them. */
      type: "template";
      items: BuilderItem[];
      mode: "append" | "replace";
      /** The template's party size, used only while the plan is still for 1. */
      people: number | null;
      /** The template's name, used only when the plan has none. */
      name: string | null;
    }
  | { type: "reset" };

export function builderReducer(
  state: BuilderDraft,
  action: BuilderAction,
): BuilderDraft {
  const next = (patch: Partial<BuilderDraft>): BuilderDraft => ({
    ...state,
    ...patch,
    updatedAt: Date.now(),
  });
  switch (action.type) {
    case "set":
      return next({ [action.field]: action.value });
    case "people":
      return next({
        people: Math.min(MaxPeople, Math.max(1, Math.round(action.value) || 1)),
      });
    case "add": {
      if (state.items.length >= MaxItems) return state;
      const at = action.after
        ? state.items.findIndex((i) => i.key === action.after) + 1
        : state.items.length;
      const items = [...state.items];
      items.splice(at > 0 ? at : items.length, 0, action.item);
      return next({ items });
    }
    case "update":
      return next({
        items: state.items.map((i) =>
          i.key === action.key ? { ...i, ...action.patch } : i,
        ),
      });
    case "remove":
      return next({ items: state.items.filter((i) => i.key !== action.key) });
    case "restore": {
      if (state.items.some((i) => i.key === action.item.key)) return state;
      const items = [...state.items];
      items.splice(Math.min(action.index, items.length), 0, action.item);
      return next({ items });
    }
    case "move": {
      const from = state.items.findIndex((i) => i.key === action.key);
      const to = from + action.by;
      if (from < 0 || to < 0 || to >= state.items.length) return state;
      const items = [...state.items];
      [items[from], items[to]] = [items[to], items[from]];
      return next({ items });
    }
    case "load":
      return action.draft;
    case "template": {
      const kept = action.mode === "replace" ? [] : state.items;
      return next({
        items: [...kept, ...action.items].slice(0, MaxItems),
        people:
          action.people && state.people === 1 ? action.people : state.people,
        name: state.name.trim() || !action.name ? state.name : action.name,
      });
    }
    case "reset":
      // Edit mode stays on the same plan; a new draft gets a new idempotency key.
      return state.planId
        ? {
            ...emptyDraft(),
            planId: state.planId,
            etag: state.etag,
            status: state.status,
            clientDraftId: state.clientDraftId,
          }
        : emptyDraft();
  }
}

/** What a placeholder still needs, e.g. "Choose a restaurant". Null when the step is complete enough. */
export function missingFor(item: BuilderItem): string | null {
  if (item.kind === "restaurant" && !item.place) return "Choose a restaurant";
  if (item.kind === "activity" && !item.place) return "Choose a place";
  if (item.kind === "movie" && !item.refId) return "Choose a movie";
  return null;
}

export type BuilderSummary = {
  /** Sum of the known estimates (whole group). */
  knownCost: number | null;
  unknownCostCount: number;
  budget: number | null;
  /** Budget minus known costs; provisional while any cost is unknown. */
  remaining: number | null;
  /** First to last timed step, in minutes (only when at least two are timed). */
  spanMinutes: number | null;
  missing: { key: string; text: string }[];
};

export function summarize(draft: BuilderDraft): BuilderSummary {
  const known = draft.items.filter((i) => i.cost !== null).map((i) => i.cost!);
  const knownCost = known.length > 0 ? known.reduce((a, b) => a + b, 0) : null;
  const budgetValue = draft.budget.trim() === "" ? null : Number(draft.budget);
  const budget =
    budgetValue !== null && Number.isFinite(budgetValue) && budgetValue >= 0
      ? budgetValue
      : null;
  const times = draft.items
    .map((i) => i.time)
    .filter((t): t is string => !!t)
    .map((t) => Number(t.slice(0, 2)) * 60 + Number(t.slice(3, 5)))
    .sort((a, b) => a - b);
  return {
    knownCost,
    unknownCostCount: draft.items.length - known.length,
    budget,
    remaining: budget !== null ? budget - (knownCost ?? 0) : null,
    spanMinutes: times.length >= 2 ? times[times.length - 1] - times[0] : null,
    missing: draft.items.flatMap((i) => {
      const text = missingFor(i);
      return text ? [{ key: i.key, text: `${text} for “${i.title}”` }] : [];
    }),
  };
}

/** Problems that block saving (not missing venues: an incomplete draft is still a valid draft). */
export function saveErrors(
  draft: BuilderDraft,
  schedule: boolean,
): { field: "date" | "time" | "items" | "budget"; text: string }[] {
  const errors: {
    field: "date" | "time" | "items" | "budget";
    text: string;
  }[] = [];
  if (draft.budget.trim() !== "" && !(Number(draft.budget) >= 0))
    errors.push({
      field: "budget",
      text: "Budget must be a number, 0 or more.",
    });
  if (schedule) {
    if (!draft.date)
      errors.push({ field: "date", text: "Pick a date to schedule the plan." });
    if (draft.items.length === 0)
      errors.push({
        field: "items",
        text: "Add at least one activity to schedule the plan.",
      });
  }
  return errors;
}

/** A new client id (crypto.randomUUID where available). */
export function newKey(): string {
  return typeof crypto !== "undefined" && "randomUUID" in crypto
    ? crypto.randomUUID()
    : `k${Date.now()}${Math.random().toString(36).slice(2)}`;
}

export function placeholder(
  kind: ItemKind,
  title: string,
  time: string | null = null,
): BuilderItem {
  return {
    key: newKey(),
    id: null,
    kind,
    title,
    time,
    end: null,
    day: null,
    place: null,
    refId: null,
    image: null,
    cost: null,
    notes: "",
  };
}

/** Checks a value loaded from browser storage; anything unexpected is dropped. */
export function parseDraft(raw: unknown): BuilderDraft | null {
  if (!raw || typeof raw !== "object") return null;
  const d = raw as Partial<BuilderDraft>;
  if (d.version !== 1 || !Array.isArray(d.items)) return null;
  const kinds: ItemKind[] = [
    "restaurant",
    "activity",
    "movie",
    "idea",
    "custom",
  ];
  const items = d.items
    .filter(
      (i): i is BuilderItem =>
        !!i &&
        typeof i.key === "string" &&
        typeof i.title === "string" &&
        kinds.includes(i.kind),
    )
    .slice(0, MaxItems)
    .map((i) => ({
      key: i.key,
      id: typeof i.id === "string" ? i.id : null,
      end:
        typeof i.end === "string" && /^\d\d:\d\d$/.test(i.end) ? i.end : null,
      day:
        typeof i.day === "string" && /^\d{4}-\d\d-\d\d$/.test(i.day)
          ? i.day
          : null,
      kind: i.kind,
      title: i.title.slice(0, 120),
      time:
        typeof i.time === "string" && /^\d\d:\d\d$/.test(i.time)
          ? i.time
          : null,
      place:
        i.place &&
        typeof i.place.placeId === "string" &&
        typeof i.place.name === "string"
          ? {
              placeId: i.place.placeId,
              name: i.place.name.slice(0, 120),
              kind: (i.place.kind === "activity"
                ? "activity"
                : "restaurant") as "activity" | "restaurant",
            }
          : null,
      refId: typeof i.refId === "string" ? i.refId : null,
      image:
        i.image &&
        typeof i.image.value === "string" &&
        ["poster", "place", "url"].includes(i.image.type)
          ? i.image
          : null,
      cost: typeof i.cost === "number" && i.cost >= 0 ? i.cost : null,
      notes: typeof i.notes === "string" ? i.notes.slice(0, 1000) : "",
    }));
  return {
    version: 1,
    clientDraftId:
      typeof d.clientDraftId === "string" &&
      /^[0-9a-f-]{36}$/i.test(d.clientDraftId)
        ? d.clientDraftId
        : newKey(),
    planId: typeof d.planId === "string" ? d.planId : null,
    etag: typeof d.etag === "string" ? d.etag : null,
    status: typeof d.status === "string" ? d.status : "draft",
    endDate:
      typeof d.endDate === "string" && /^\d{4}-\d\d-\d\d$/.test(d.endDate)
        ? d.endDate
        : "",
    endTime:
      typeof d.endTime === "string" && /^\d\d:\d\d$/.test(d.endTime)
        ? d.endTime
        : "",
    notes: typeof d.notes === "string" ? d.notes.slice(0, 1000) : "",
    name: typeof d.name === "string" ? d.name.slice(0, 120) : "",
    date:
      typeof d.date === "string" && /^\d{4}-\d\d-\d\d$/.test(d.date)
        ? d.date
        : "",
    time:
      typeof d.time === "string" && /^\d\d:\d\d$/.test(d.time) ? d.time : "",
    people:
      typeof d.people === "number"
        ? Math.min(MaxPeople, Math.max(1, Math.round(d.people)))
        : 1,
    budget: typeof d.budget === "string" ? d.budget.slice(0, 12) : "",
    area: typeof d.area === "string" ? d.area.slice(0, 100) : "",
    items,
    updatedAt: typeof d.updatedAt === "number" ? d.updatedAt : Date.now(),
  };
}

/** The API's body for saving (POST /api/plans and PUT /api/plans/{id}): the plan's fields and the itinerary in order. */
export function toSaveBody(draft: BuilderDraft) {
  const at = (day: string, time: string) => `${day}T${time}:00`;
  const nextDay = (day: string) => {
    const d = new Date(`${day}T00:00:00Z`);
    d.setUTCDate(d.getUTCDate() + 1);
    return d.toISOString().slice(0, 10);
  };
  return {
    title: draft.name.trim() || null,
    startDate: draft.date || null,
    endDate: draft.date ? draft.endDate || draft.date : null,
    startTime: draft.date && draft.time ? `${draft.time}:00` : null,
    endTime:
      draft.date && draft.time && draft.endTime ? `${draft.endTime}:00` : null,
    area: draft.area.trim() || null,
    partySize: draft.people,
    budgetAmount: draft.budget.trim() === "" ? null : Number(draft.budget),
    notes: draft.notes.trim() || null,
    items: draft.items.map((i) => {
      const day = i.day ?? draft.date;
      const startsAt = day && i.time ? at(day, i.time) : null;
      const endsAt =
        day && i.time && i.end
          ? at(i.end > i.time ? day : nextDay(day), i.end)
          : null;
      const itemType =
        i.kind === "movie" && i.refId
          ? "title"
          : i.kind === "idea" && i.refId
            ? "experience"
            : "custom";
      return {
        id: i.id,
        stepKind: i.kind,
        itemType,
        referenceId: itemType === "custom" ? null : i.refId,
        title: itemType === "custom" ? i.title.trim() || "Untitled step" : null,
        startsAt,
        endsAt,
        estimatedCost: i.cost,
        notes: i.notes.trim() || null,
        placeId: i.place ? i.place.placeId || null : null,
        placeName: i.place?.name ?? null,
        placeKind: i.place?.kind ?? null,
      };
    }),
  };
}

/** The parts of a saved plan the builder needs (a subset of the API's PlanDetails). */
export type SavedPlanForBuilder = {
  version?: string | null;
  notes: string | null;
  budgetAmount: number | null;
  plan: {
    id: string;
    title: string;
    status: string;
    startDate: string | null;
    endDate: string | null;
    startTime?: string | null;
    endTime?: string | null;
    area?: string | null;
    partySize?: number;
  };
  items: {
    id: string;
    itemType: string;
    stepKind: string;
    referenceId: string | null;
    title: string;
    posterPath: string | null;
    startsAt: string | null;
    endsAt: string | null;
    estimatedCost: number | null;
    notes: string | null;
    placeId?: string | null;
    placeName?: string | null;
    place?: {
      kind?: string | null;
      facts?: { photoName?: string | null } | null;
    } | null;
  }[];
};

/** A saved plan as a builder draft (edit mode). `ideaPhoto` gives an idea's photo URL for its thumbnail. */
export function fromSaved(
  saved: SavedPlanForBuilder,
  ideaPhoto: (id: string) => string | null = () => null,
): BuilderDraft {
  const p = saved.plan;
  const date = p.startDate ?? "";
  const kinds: ItemKind[] = [
    "restaurant",
    "activity",
    "movie",
    "idea",
    "custom",
  ];
  return {
    ...emptyDraft(),
    planId: p.id,
    etag: saved.version ?? null,
    status: p.status,
    name: p.title,
    date,
    endDate: p.endDate && p.endDate !== date ? p.endDate : "",
    time: p.startTime?.slice(0, 5) ?? "",
    endTime: p.endTime?.slice(0, 5) ?? "",
    people: p.partySize ?? 1,
    budget: saved.budgetAmount === null ? "" : String(saved.budgetAmount),
    area: p.area ?? "",
    notes: saved.notes ?? "",
    items: saved.items.map((i): BuilderItem => {
      const kind = kinds.includes(i.stepKind as ItemKind)
        ? (i.stepKind as ItemKind)
        : "custom";
      const day = i.startsAt?.slice(0, 10) ?? null;
      const photo = i.place?.facts?.photoName ?? null;
      const idea =
        i.itemType === "experience" && i.referenceId
          ? ideaPhoto(i.referenceId)
          : null;
      return {
        key: newKey(),
        id: i.id,
        kind,
        title: i.title,
        time: i.startsAt?.slice(11, 16) ?? null,
        end: i.endsAt?.slice(11, 16) ?? null,
        day: day && day !== date ? day : null,
        place: i.placeName
          ? {
              placeId: i.placeId ?? "",
              name: i.placeName,
              kind:
                kind === "restaurant" || i.place?.kind === "restaurant"
                  ? "restaurant"
                  : "activity",
            }
          : null,
        refId: i.itemType === "custom" ? null : i.referenceId,
        image: i.posterPath
          ? { type: "poster", value: i.posterPath }
          : photo
            ? { type: "place", value: photo }
            : idea
              ? { type: "url", value: idea }
              : null,
        cost: i.estimatedCost,
        notes: i.notes ?? "",
      };
    }),
    updatedAt: Date.now(),
  };
}

/** The draft's saved content, to tell whether anything changed (ignores client keys, thumbnails and timestamps). */
export function contentOf(draft: BuilderDraft): string {
  return JSON.stringify(toSaveBody(draft));
}

/** What a shared plan exposes (a subset of the API's SharedPlan) — all a copy may use. */
export type SharedPlanForCopy = {
  title: string;
  startDate: string | null;
  endDate: string | null;
  startTime?: string | null;
  endTime?: string | null;
  area?: string | null;
  partySize?: number;
  budgetAmount?: number | null;
  items: {
    itemType: string;
    stepKind: string;
    referenceId: string | null;
    title: string;
    posterPath: string | null;
    startsAt: string | null;
    endsAt: string | null;
    placeName: string | null;
    estimatedCost?: number | null;
    place?: {
      placeId?: string | null;
      kind?: string | null;
      facts?: { photoName?: string | null } | null;
    } | null;
  }[];
};

/**
 * "Make this plan mine": an independent new draft from a shared plan (spec §15). Only what friends could see is copied;
 * never notes, guests, ids or the owner. Costs only when the owner showed them. A new draft id, so saving makes a new plan.
 */
export function fromShared(shared: SharedPlanForCopy): BuilderDraft {
  const copy = fromSaved({
    version: null,
    notes: null,
    budgetAmount: shared.budgetAmount ?? null,
    plan: {
      id: "",
      title: shared.title,
      status: "draft",
      startDate: shared.startDate,
      endDate: shared.endDate,
      startTime: shared.startTime,
      endTime: shared.endTime,
      area: shared.area,
      partySize: shared.partySize,
    },
    items: shared.items.map((i) => ({
      id: "",
      itemType: i.itemType,
      stepKind: i.stepKind,
      referenceId: i.referenceId,
      title: i.title,
      posterPath: i.posterPath,
      startsAt: i.startsAt,
      endsAt: i.endsAt,
      estimatedCost: i.estimatedCost ?? null,
      notes: null,
      placeId: i.place?.placeId ?? null,
      placeName: i.placeName,
      place: i.place,
    })),
  });
  return {
    ...copy,
    planId: null,
    etag: null,
    status: "draft",
    items: copy.items.map((i) => ({ ...i, id: null })),
  };
}
