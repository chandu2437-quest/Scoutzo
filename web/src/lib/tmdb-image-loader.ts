"use client";

/**
 * next/image loader for TMDB images (configured as `images.loaderFile` in next.config.ts).
 *
 * TMDB's CDN already serves every image in fixed widths, so instead of having the Next.js server download
 * and re-encode posters, each srcset entry points straight at the nearest TMDB size.
 *
 * Components pass `src` as `/tmdb/poster/<path>` or `/tmdb/backdrop/<path>` (see `tmdbSrc`).
 * It also sizes the Unsplash card photos (see src/lib/photos.ts).
 */

const base = "https://image.tmdb.org/t/p";

// Widths TMDB publishes per image type (https://developer.themoviedb.org/docs/image-basics).
const widths = {
  poster: [92, 154, 185, 342, 500, 780],
  backdrop: [300, 780, 1280],
  logo: [45, 92, 154, 185],
  profile: [45, 185, 632],
} as const;

export type TmdbImageKind = keyof typeof widths;

export default function tmdbImageLoader({ src, width, quality }: { src: string; width: number; quality?: number }): string {
  // Place photos go through our /place-photo redirect (the provider key stays on the server).
  if (src.startsWith("/place-photo?")) {
    return `${src}&w=${Math.min(width, 1200)}`;
  }

  // Unsplash photos are hotlinked (their API guidelines) and resized by Unsplash's own image CDN.
  if (src.startsWith("https://images.unsplash.com/")) {
    const url = new URL(src);
    url.searchParams.set("w", String(width));
    url.searchParams.set("q", String(quality ?? 70));
    url.searchParams.set("auto", "format");
    url.searchParams.set("fit", "max");
    return url.toString();
  }

  const match = /^\/tmdb\/(poster|backdrop|logo|profile)(\/.+)$/.exec(src);
  if (!match) return src;

  const kind = match[1] as TmdbImageKind;
  const sizes: readonly number[] = widths[kind];
  const size = sizes.find((w) => w >= width) ?? sizes[sizes.length - 1];
  return `${base}/w${size}${match[2]}`;
}
