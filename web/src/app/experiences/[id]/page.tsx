import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { OccasionIcon } from "@/components/occasion-icon";
import { SaveButton } from "@/components/save-button";
import { getExperience, getExperienceTags, getOccasions } from "@/lib/api/experiences";
import { getCurrentUser, sessionFetch, type CollectionMembership } from "@/lib/api/session";
import { categoryWashClass, costLabel, durationLabel, settingLabel } from "@/lib/experience-format";
import { experiencePhoto, withReferral } from "@/lib/photos";

type Props = PageProps<"/experiences/[id]">;

export async function generateMetadata(props: Props): Promise<Metadata> {
  const { id } = await props.params;
  const details = await getExperience(id);
  return details ? { title: details.experience.title, description: details.experience.summary } : { title: "Not found" };
}

export default function ExperiencePage(props: Props) {
  return (
    <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading idea" />}>
      <ExperienceContent params={props.params} searchParams={props.searchParams} />
    </Suspense>
  );
}

async function ExperienceContent({ params, searchParams }: Pick<Props, "params" | "searchParams">) {
  const [{ id }, query] = await Promise.all([params, searchParams]);
  const [details, occasions, tags] = await Promise.all([getExperience(id), getOccasions(), getExperienceTags()]);
  if (!details) notFound();
  const { experience: e } = details;

  const from = occasions.find((o) => o.code === query.from);
  const names = new Map([...tags.categories, ...tags.goodFor, ...occasions].map((t) => [t.code, t.name]));
  const duration = durationLabel(e.durationMinutes);
  const cost = costLabel(e.costLevel);
  const isMovie = e.categories.includes("movies");
  const photo = experiencePhoto(e);

  return (
    <article className="space-y-8">
      <nav className="text-sm text-muted">
        <Link href={from ? `/discover/${from.code}` : "/"} className="hover:text-accent">
          ← {from ? from.name : "Home"}
        </Link>
      </nav>

      {photo && (
        <figure className="space-y-1.5">
          <div className="relative aspect-[5/2] overflow-hidden rounded-2xl border border-border bg-surface-2">
            <Image src={photo.src} alt={photo.alt} fill priority sizes="(min-width: 1280px) 1232px, 100vw" className="object-cover" />
          </div>
          <figcaption className="text-right text-xs text-muted">
            Photo by{" "}
            <a href={withReferral(photo.photographerUrl)} target="_blank" rel="noopener noreferrer" className="hover:text-accent">
              {photo.photographer}
            </a>{" "}
            on{" "}
            <a href={withReferral(photo.pageUrl)} target="_blank" rel="noopener noreferrer" className="hover:text-accent">
              {photo.provider}
            </a>
          </figcaption>
        </figure>
      )}

      <header className={`space-y-4 rounded-2xl border border-border bg-gradient-to-br ${categoryWashClass(e.categories)} to-surface p-6 sm:p-10`}>
        {!photo && <OccasionIcon code={from?.code ?? e.occasions[0] ?? "surprise-me"} className="size-9 text-fg/80" />}
        <h1 className="max-w-3xl text-balance text-3xl font-semibold tracking-tight sm:text-4xl">{e.title}</h1>
        <p className="max-w-2xl text-lg text-muted">{e.summary}</p>
        <Suspense fallback={<div className="h-10 w-28 animate-pulse rounded-lg bg-surface-2" />}>
          <SaveSection experienceId={e.id} />
        </Suspense>
      </header>

      <div className="grid gap-8 lg:grid-cols-[1fr_18rem]">
        <div className="space-y-6">
          <p className="max-w-3xl leading-relaxed">{details.description}</p>

          {isMovie && (
            <div className="flex flex-wrap gap-3">
              <Link href="/releases?when=now" className="rounded-lg border border-border px-4 py-2 text-sm hover:border-accent">
                What&apos;s in theatres →
              </Link>
              <Link href="/browse" className="rounded-lg border border-border px-4 py-2 text-sm hover:border-accent">
                Find something to stream →
              </Link>
            </div>
          )}

          <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
            {details.isEditorial
              ? "This is a Quest idea, not a specific venue. Quest will suggest real places and events once it has licensed sources for them, with their hours and prices shown alongside where the data came from."
              : `From ${details.source.provider}, updated ${new Date(details.source.updatedAt).toLocaleDateString("en")}.`}
          </p>
          <p className="text-sm text-muted">Adding ideas to a plan with a date and time is coming soon.</p>
        </div>

        <aside className="space-y-4 rounded-xl border border-border bg-surface p-5 text-sm">
          {e.setting && <Fact label="Where">{settingLabel(e.setting)}</Fact>}
          {duration && <Fact label="How long">{duration} (typical)</Fact>}
          {cost && <Fact label="Cost">{cost} (estimate)</Fact>}
          {details.price && (
            <Fact label="Price">
              {details.price.min ?? "?"}–{details.price.max ?? "?"} {details.price.currency}
            </Fact>
          )}
          <Fact label="Good for">{e.goodFor.map((g) => names.get(g) ?? g).join(", ")}</Fact>
          <div>
            <p className="text-xs font-medium uppercase tracking-wide text-muted">Occasions</p>
            <ul className="mt-2 flex flex-wrap gap-2">
              {e.occasions.map((o) => (
                <li key={o}>
                  <Link href={`/discover/${o}`} className="block rounded-full border border-border px-3 py-1 text-xs hover:border-accent">
                    {names.get(o) ?? o}
                  </Link>
                </li>
              ))}
            </ul>
          </div>
          <div>
            <p className="text-xs font-medium uppercase tracking-wide text-muted">Categories</p>
            <p className="mt-1">{e.categories.map((c) => names.get(c) ?? c).join(", ")}</p>
          </div>
        </aside>
      </div>
    </article>
  );
}

function Fact({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <p className="text-xs font-medium uppercase tracking-wide text-muted">{label}</p>
      <p className="mt-1">{children}</p>
    </div>
  );
}

async function SaveSection({ experienceId }: { experienceId: string }) {
  const user = await getCurrentUser();
  const item = { type: "experience", id: experienceId } as const;
  const returnTo = `/experiences/${experienceId}`;
  if (!user) return <SaveButton item={item} returnTo={returnTo} initial={null} />;
  const result = await sessionFetch<CollectionMembership[]>(`/api/collections/membership?itemType=experience&itemId=${experienceId}`);
  return <SaveButton item={item} returnTo={returnTo} initial={result.ok ? result.data : null} />;
}
