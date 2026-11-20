import Image from "next/image";
import Link from "next/link";
import { categoryWashClass, costLabel, durationLabel, settingLabel } from "@/lib/experience-format";
import { experiencePhoto } from "@/lib/photos";
import { OccasionIcon } from "./occasion-icon";

type CardExperience = {
  id: string;
  slug?: string;
  title: string;
  summary: string;
  /** Omitted when unknown (e.g. a saved item), so no label is guessed. */
  setting?: "atHome" | "out" | "either";
  durationMinutes?: number | null;
  costLevel?: "free" | "low" | "medium" | "high" | null;
  occasions: string[];
  categories: string[];
};

/** A card for an editorial idea. Duration and cost are estimates, so they are shown as plain hints, never as prices. */
export function ExperienceCard({ experience, occasion }: { experience: CardExperience; occasion?: string }) {
  const meta = [experience.setting ? settingLabel(experience.setting) : null, durationLabel(experience.durationMinutes), costLabel(experience.costLevel)].filter(
    (m): m is string => !!m,
  );
  const icon = occasion && occasion !== "surprise-me" ? occasion : (experience.occasions[0] ?? "surprise-me");
  const href = occasion ? `/experiences/${experience.id}?from=${encodeURIComponent(occasion)}` : `/experiences/${experience.id}`;
  const photo = experiencePhoto(experience);

  return (
    <Link
      href={href}
      className="group flex h-full flex-col overflow-hidden rounded-xl border border-border bg-surface transition hover:border-accent focus-visible:border-accent"
    >
      {photo ? (
        <div className="relative aspect-[16/10] overflow-hidden bg-surface-2">
          <Image
            src={photo.src}
            alt=""
            fill
            sizes="(min-width: 1024px) 400px, (min-width: 640px) 50vw, 100vw"
            className="object-cover transition-transform duration-300 group-hover:scale-[1.03] motion-reduce:transition-none"
          />
        </div>
      ) : (
        <div className={`flex h-20 items-end justify-between bg-gradient-to-br ${categoryWashClass(experience.categories)} to-transparent px-4 pb-3`}>
          <OccasionIcon code={icon} className="size-7 text-fg/80" />
        </div>
      )}
      <div className="flex flex-1 flex-col gap-2 p-4">
        <h3 className="font-semibold leading-snug group-hover:text-accent">{experience.title}</h3>
        <p className="text-sm text-muted">{experience.summary}</p>
        <p className="mt-auto pt-2 text-xs text-muted">{meta.join(" · ")}</p>
      </div>
    </Link>
  );
}

export function ExperienceGridSkeleton({ count = 6 }: { count?: number }) {
  return (
    <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3" aria-label="Loading ideas">
      {Array.from({ length: count }, (_, i) => (
        <li key={i} className="h-72 animate-pulse rounded-xl bg-surface" />
      ))}
    </ul>
  );
}
