import Image from "next/image";
import { isTmdbPath, tmdbSrc } from "./poster";

/** Provider mark: the provider's logo from the feed (TMDB image), otherwise a monogram. */
export function ProviderBadge({ id, name, logoPath }: { id: string; name: string; logoPath?: string | null }) {
  if (isTmdbPath(logoPath)) {
    return (
      <span className="relative size-9 shrink-0 overflow-hidden rounded-lg bg-surface-2">
        <Image src={tmdbSrc("logo", logoPath)} alt="" fill sizes="36px" className="object-cover" />
      </span>
    );
  }
  let hash = 0;
  for (const c of id) hash = (hash * 31 + c.charCodeAt(0)) | 0;
  const hue = Math.abs(hash) % 360;
  const initials = name
    .split(/\s+/)
    .map((w) => w[0])
    .join("")
    .slice(0, 2)
    .toUpperCase();
  return (
    <span
      aria-hidden
      className="grid size-9 shrink-0 place-items-center rounded-lg text-xs font-bold text-white"
      style={{ background: `hsl(${hue} 55% 38%)` }}
    >
      {initials}
    </span>
  );
}
