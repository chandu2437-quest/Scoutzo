import Image from "next/image";
import Link from "next/link";
import type { Occasion } from "@/lib/api/experiences";
import { occasionPhoto } from "@/lib/photos";
import { OccasionIcon } from "./occasion-icon";

/** The homepage's first interaction: one tap on an occasion shows ideas straight away. */
export function OccasionCards({ occasions, current }: { occasions: Occasion[]; current?: string }) {
  return (
    <ul className="grid grid-cols-2 gap-3 sm:grid-cols-4 lg:grid-cols-7">
      {occasions.map((o) => {
        const active = o.code === current;
        const photo = occasionPhoto(o.code);
        return (
          <li key={o.code}>
            <Link
              href={`/discover/${o.code}`}
              aria-current={active ? "page" : undefined}
              className={`group flex h-full flex-col overflow-hidden rounded-xl border transition ${
                active ? "border-accent bg-accent/10" : "border-border bg-surface hover:border-accent"
              }`}
            >
              {photo && (
                <div className="relative aspect-[16/10] overflow-hidden bg-surface-2">
                  <Image
                    src={photo.src}
                    alt=""
                    fill
                    sizes="(min-width: 1024px) 180px, (min-width: 640px) 25vw, 50vw"
                    className="object-cover transition-transform duration-300 group-hover:scale-[1.04] motion-reduce:transition-none"
                  />
                </div>
              )}
              <div className={`flex flex-1 flex-col gap-3 p-4 ${photo ? "pt-0" : ""}`}>
                <span
                  className={`relative z-10 grid size-10 place-items-center rounded-full ${photo ? "-mt-5 ring-4 ring-surface" : ""} ${
                    active ? "bg-accent text-accent-fg" : "bg-surface-2 text-accent"
                  }`}
                >
                  <OccasionIcon code={o.code} className="size-5" />
                </span>
                <span>
                  <span className="block font-semibold group-hover:text-accent">{o.name}</span>
                  <span className="mt-0.5 block text-xs text-muted">{o.tagline}</span>
                </span>
              </div>
            </Link>
          </li>
        );
      })}
    </ul>
  );
}

export function OccasionCardsSkeleton() {
  return (
    <ul className="grid grid-cols-2 gap-3 sm:grid-cols-4 lg:grid-cols-7" aria-label="Loading occasions">
      {Array.from({ length: 7 }, (_, i) => (
        <li key={i} className="h-48 animate-pulse rounded-xl bg-surface" />
      ))}
    </ul>
  );
}
