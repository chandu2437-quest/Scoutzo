"use client";

/**
 * next/image loader for TMDB images (configured as `images.loaderFile` in next.config.ts).
 *
 * TMDB's CDN already serves every image in fixed widths, so instead of having the Next.js server download
 * and re-encode posters, each srcset entry points straight at the nearest TMDB size.
 *
 * Components pass `src` as `/tmdb/poster/<path>` or `/tmdb/backdrop/<path>` (see `tmdbSrc`).
 */

const base = "https://image.tmdb.org/t/p";

// Widths TMDB publishes per image type (https://developer.themoviedb.org/docs/image-basics).
const widths = {
  poster: [92, 154, 185, 342, 500, 780],
  backdrop: [300, 780, 1280],
} as const;

export type TmdbImageKind = keyof typeof widths;

export default function tmdbImageLoader({ src, width }: { src: string; width: number; quality?: number }): string {
  const match = /^\/tmdb\/(poster|backdrop)(\/.+)$/.exec(src);
  if (!match) return src;

  const kind = match[1] as TmdbImageKind;
  const sizes: readonly number[] = widths[kind];
  const size = sizes.find((w) => w >= width) ?? sizes[sizes.length - 1];
  return `${base}/w${size}${match[2]}`;
}
