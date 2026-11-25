import "server-only";

import { cacheLife } from "next/cache";
import { apiGet, type Schemas } from "./client";

export type Occasion = Schemas["Occasion"];
export type ExperienceSummary = Schemas["ExperienceSummary"];
export type ExperienceDetails = Schemas["ExperienceDetails"];
export type ExperienceSetting = Schemas["ExperienceSetting"];
export type ExperienceTags = Schemas["ExperienceTags"];
export type TagValue = Schemas["TagValue"];
export type PagedExperiences = Schemas["PagedResultOfExperienceSummary"];

export type ExperienceFilters = {
  occasion?: string;
  category?: string;
  setting?: Exclude<ExperienceSetting, "either">;
  goodFor?: string;
  country?: string;
  q?: string;
  page?: number;
  pageSize?: number;
};

// Occasions and tags are fixed reference data; experiences are editorial seed data that changes rarely.

export async function getOccasions(): Promise<Occasion[]> {
  "use cache";
  cacheLife("days");
  return (await apiGet<Occasion[]>("/api/experiences/occasions")) ?? [];
}

export async function getExperienceTags(): Promise<ExperienceTags> {
  "use cache";
  cacheLife("days");
  return (await apiGet<ExperienceTags>("/api/experiences/tags")) ?? { categories: [], goodFor: [] };
}

export async function listExperiences(filters: ExperienceFilters): Promise<PagedExperiences> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<PagedExperiences>("/api/experiences", filters))!;
}

export async function getExperience(id: string): Promise<ExperienceDetails | null> {
  "use cache";
  cacheLife("hours");
  return apiGet<ExperienceDetails>(`/api/experiences/${encodeURIComponent(id)}`);
}

export type ExperienceTemplate = Schemas["ExperienceTemplate"];

/** The active planning templates (steps, timing rules). Served from memory by the API; cached here for hours. */
export async function getTemplates(): Promise<ExperienceTemplate[]> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<ExperienceTemplate[]>("/api/experiences/templates")) ?? [];
}

/** The template that plans an idea (by the idea's slug), if any. */
export async function getTemplateForIdea(ideaSlug: string): Promise<ExperienceTemplate | null> {
  return (await getTemplates()).find((t) => t.ideaSlug === ideaSlug) ?? null;
}

export type PlannableIdea = { template: ExperienceTemplate; ideaId: string; title: string; summary: string };

/**
 * Templates joined to the idea pages that plan them (by the idea's slug), for "Plan it now" links. At-home templates are
 * left out until streaming is connected (they can only be ideas).
 */
export async function getPlannableIdeas(): Promise<PlannableIdea[]> {
  "use cache";
  cacheLife("hours");
  const [templates, ideas] = await Promise.all([getTemplates(), apiGet<PagedExperiences>("/api/experiences", { pageSize: 100 })]);
  const bySlug = new Map((ideas?.items ?? []).map((i) => [i.slug, i]));
  return templates.flatMap((t) => {
    const idea = t.ideaSlug ? bySlug.get(t.ideaSlug) : undefined;
    return idea && t.setting !== "atHome" ? [{ template: t, ideaId: idea.id, title: idea.title, summary: idea.summary }] : [];
  });
}

/** The ideas to plan for an occasion, its best fits first. */
export async function getPlannableFor(occasion: string): Promise<PlannableIdea[]> {
  const priority = (p: PlannableIdea) => p.template.occasions.find((o) => o.occasion === occasion)?.priority;
  return (await getPlannableIdeas())
    .filter((p) => priority(p) !== undefined)
    .sort((a, b) => priority(a)! - priority(b)!);
}
