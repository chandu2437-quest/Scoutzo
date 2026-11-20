import Image from "next/image";

const tmdbImageBase = "https://image.tmdb.org/t/p";

/** Layer 2 stub data uses placeholder paths; real TMDB paths arrive in layer 3. */
function isRealTmdbPath(path: string | null): path is string {
  return !!path && !path.startsWith("/stub/");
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
  /** TMDB size bucket, e.g. w342 for grids and w500 for detail pages. */
  size?: "w185" | "w342" | "w500";
  sizes?: string;
  priority?: boolean;
};

export function Poster({ id, title, path, size = "w342", sizes = "(min-width: 1024px) 16vw, (min-width: 640px) 25vw, 45vw", priority }: PosterProps) {
  return (
    <div className="relative aspect-[2/3] w-full overflow-hidden rounded-lg bg-surface-2 ring-1 ring-border">
      {isRealTmdbPath(path) ? (
        <Image src={`${tmdbImageBase}/${size}${path}`} alt={`${title} poster`} fill sizes={sizes} priority={priority} className="object-cover" />
      ) : (
        <PosterFallback id={id} title={title} />
      )}
    </div>
  );
}

function PosterFallback({ id, title }: { id: string; title: string }) {
  const h = hue(id);
  return (
    <div
      role="img"
      aria-label={`${title} (poster not available yet)`}
      className="absolute inset-0 flex items-end p-3"
      style={{ background: `linear-gradient(160deg, hsl(${h} 45% 32%), hsl(${(h + 40) % 360} 50% 14%))` }}
    >
      <span className="line-clamp-4 text-balance text-base font-semibold leading-tight text-white/90">{title}</span>
    </div>
  );
}
