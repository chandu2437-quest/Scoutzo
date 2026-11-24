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
