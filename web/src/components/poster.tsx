import Image from "next/image";
import type { TmdbImageKind } from "@/lib/tmdb-image-loader";

/** Real TMDB paths look like `/f89U3ADr1oiB1s9GkdPOEpXUk5H.jpg`; the API's sample data uses `/stub/...` placeholders. */
export function isTmdbPath(path: string | null | undefined): path is string {
  return !!path && path.startsWith("/") && !path.startsWith("/stub/");
}

/** The `src` the TMDB image loader understands. */
export function tmdbSrc(kind: TmdbImageKind, path: string): string {
  return `/tmdb/${kind}${path}`;
}

function hue(seed: string): number {
  let hash = 0;
  for (const char of seed) hash = (hash * 31 + char.charCodeAt(0)) | 0;
  return Math.abs(hash) % 360;
}

type PosterProps = {
  id: string;
  title: string;
  path: string | null;
  /** How wide the poster renders; the loader picks the nearest TMDB size for each screen density. */
  sizes?: string;
  priority?: boolean;
};

export function Poster({ id, title, path, sizes = "(min-width: 1024px) 16vw, (min-width: 640px) 25vw, 45vw", priority }: PosterProps) {
  return (
    <div className="relative aspect-[2/3] w-full overflow-hidden rounded-lg bg-surface-2 ring-1 ring-border">
      {isTmdbPath(path) ? (
        <Image src={tmdbSrc("poster", path)} alt={`${title} poster`} fill sizes={sizes} priority={priority} className="object-cover" />
      ) : (
        <PosterFallback id={id} title={title} />
      )}
    </div>
  );
}

/** Wide still from the title, faded into the page background so text below stays readable. */
export function Backdrop({ path }: { path: string | null }) {
  if (!isTmdbPath(path)) return null;
  return (
    <div className="relative -mt-2 h-48 overflow-hidden rounded-xl sm:h-72 lg:h-96">
      <Image src={tmdbSrc("backdrop", path)} alt="" fill sizes="(min-width: 1280px) 1280px, 100vw" priority className="object-cover" />
      <div aria-hidden className="absolute inset-0 bg-linear-to-t from-bg via-bg/30 to-transparent" />
    </div>
  );
}

function PosterFallback({ id, title }: { id: string; title: string }) {
  const h = hue(id);
  return (
    <div
      role="img"
      aria-label={`${title} (no poster available)`}
      className="absolute inset-0 flex items-end p-3"
      style={{ background: `linear-gradient(160deg, hsl(${h} 45% 32%), hsl(${(h + 40) % 360} 50% 14%))` }}
    >
      <span className="line-clamp-4 text-balance text-base font-semibold leading-tight text-white/90">{title}</span>
    </div>
  );
}
