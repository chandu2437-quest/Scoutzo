/**
 * Plan templates (spec v4 §6, P1): a few editorial shapes of an outing plus every multi-step idea from the Experiences
 * module. Choosing one adds editable placeholders ("Dinner · Choose a restaurant →"), never venues, times of shows or prices.
 * Pure functions, shared by the builder and the server action that lists idea templates.
 */
import { placeholder, type BuilderItem, type ItemKind } from "./plan-builder";

export type TemplateStep = {
  kind: ItemKind;
  title: string;
  /** Editorial estimate of how long the step takes: the step's duration estimate, and the gap to the next suggested start. */
  minutes: number;
};

export type PlanTemplate = {
  /** "date-night", or "idea:{experienceId}" for an idea's steps. */
  id: string;
  title: string;
  icon: string;
  /** One line under the title: the steps in order. */
  note: string;
  /** A sensible party size (Date night is for two); applied only while the plan is still for 1. */
  people: number | null;
  steps: TemplateStep[];
};

const built: Omit<PlanTemplate, "note">[] = [
  {
    id: "date-night",
    title: "Date night",
    icon: "💞",
    people: 2,
    steps: [
      { kind: "restaurant", title: "Dinner", minutes: 90 },
      { kind: "movie", title: "Movie", minutes: 150 },
      { kind: "restaurant", title: "Dessert", minutes: 45 },
    ],
  },
  {
    id: "friends",
    title: "Friends' day out",
    icon: "🎳",
    people: null,
    steps: [
      { kind: "activity", title: "Activity", minutes: 90 },
      { kind: "restaurant", title: "Meal", minutes: 75 },
    ],
  },
  {
    id: "stay-in",
    title: "Stay in",
    icon: "🛋",
    people: null,
    steps: [
      { kind: "custom", title: "Food: cook or order in", minutes: 60 },
      { kind: "movie", title: "Something to stream", minutes: 120 },
      { kind: "custom", title: "Games", minutes: 60 },
    ],
  },
];

const noted = (t: Omit<PlanTemplate, "note">): PlanTemplate => ({
  ...t,
  note: t.steps.map((s) => s.title).join(" → "),
});

export const builtInTemplates: PlanTemplate[] = built.map(noted);

/** Our step kind for an idea step's place search ("movie theater" → movie, "dessert shop" → restaurant). */
export function kindForSearch(search: string): ItemKind {
  const s = search.toLowerCase();
  if (/movie|cinema|theat(er|re)/.test(s)) return "movie";
  if (
    /restaurant|cafe|café|coffee|dessert|bakery|brunch|bar\b|food|ice cream|tea/.test(
      s,
    )
  )
    return "restaurant";
  return "activity";
}

/** An idea with two or more steps ("Dinner and a movie") as a template; null for single-step ideas. */
export function ideaTemplate(idea: {
  id: string;
  title: string;
  steps: { label: string; placeSearch: string; minutes: number }[];
}): PlanTemplate | null {
  if (idea.steps.length < 2) return null;
  return noted({
    id: `idea:${idea.id}`,
    title: idea.title,
    icon: "✦",
    people: null,
    steps: idea.steps.map((s) => ({
      kind: kindForSearch(s.placeSearch),
      title: s.label,
      minutes: s.minutes,
    })),
  });
}

function addMinutes(time: string, minutes: number): string | null {
  const m = /^(\d{2}):(\d{2})$/.exec(time);
  if (!m) return null;
  const total = Number(m[1]) * 60 + Number(m[2]) + minutes;
  // Suggestions stop at midnight: a step after that would belong to the next day, which the person sets themselves.
  if (total >= 24 * 60) return null;
  return `${String(Math.floor(total / 60)).padStart(2, "0")}:${String(total % 60).padStart(2, "0")}`;
}

/**
 * The template's steps as new placeholders. With a start time (the plan's, or the end of the last timed step when adding
 * after existing steps), each step gets a suggested start one after another; otherwise steps have no time. Each step's duration is the template's estimate (editable).
 */
export function instantiate(
  template: PlanTemplate,
  start: string | null,
): BuilderItem[] {
  let at = start;
  return template.steps.map((s) => {
    const item = placeholder(s.kind, s.title, at, s.minutes);
    at = at ? addMinutes(at, s.minutes) : null;
    return item;
  });
}

/** Where steps appended after `items` would start: the plan's start when empty, else unknown (times stay the person's). */
export function startFor(
  items: BuilderItem[],
  planTime: string,
  mode: "append" | "replace",
): string | null {
  if (!planTime) return null;
  return mode === "replace" || items.length === 0 ? planTime : null;
}
