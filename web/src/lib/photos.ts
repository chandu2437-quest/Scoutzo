// Card photos from Unsplash, chosen with scripts/photos/fetch-photos.mjs and recorded in photo-credits.json.
// Unsplash's API guidelines: images are hotlinked from images.unsplash.com (sized by the image loader), and the
// photographer and Unsplash are credited with utm links. Cards without a photo keep their colour band.

import credits from "./photo-credits.json";

export type Photo = {
  /** An images.unsplash.com URL; the image loader adds the width and crop. */
  src: string;
  alt: string;
  photographer: string;
  photographerUrl: string;
  pageUrl: string;
  provider: string;
};

type Entry = Photo & { id?: string | null };

const entries = credits as Record<string, Entry>;
const byExperienceId = new Map(
  Object.entries(entries)
    .filter(([key, e]) => key.startsWith("experience:") && e.id)
    .map(([, e]) => [e.id as string, e]),
);

export function occasionPhoto(code: string): Photo | null {
  return entries[`occasion:${code}`] ?? null;
}

/** By slug when known, otherwise by id (saved items carry only the id). */
export function experiencePhoto({ id, slug }: { id: string; slug?: string }): Photo | null {
  return (slug ? entries[`experience:${slug}`] : undefined) ?? byExperienceId.get(id) ?? null;
}

/** Unsplash asks for these on every link back to it. */
export function withReferral(url: string): string {
  return `${url}${url.includes("?") ? "&" : "?"}utm_source=scoutzo&utm_medium=referral`;
}

/** Unsplash's home page, for the general credit. */
export const unsplashHome = withReferral("https://unsplash.com/");
