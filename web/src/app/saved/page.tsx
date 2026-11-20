import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { NewCollectionForm } from "@/components/collection-forms";
import { BookmarkIcon } from "@/components/icons";
import { isTmdbPath, tmdbSrc } from "@/components/poster";
import { getCurrentUser, sessionGet, type CollectionSummary } from "@/lib/api/session";

export const metadata: Metadata = { title: "Saved" };

export default function SavedPage() {
  return (
    <div className="space-y-6">
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading your collections" />}>
        <Collections />
      </Suspense>
    </div>
  );
}

async function Collections() {
  const user = await getCurrentUser();
  if (!user) redirect("/login?next=/saved");
  const collections = await sessionGet<CollectionSummary[]>("/api/collections");
  const total = collections.reduce((n, c) => n + c.itemCount, 0);

  return (
    <>
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Saved</h1>
          <p className="mt-1 text-sm text-muted">
            {total === 0 ? "Nothing saved yet. Use Save on any idea or title to keep it here." : `${total} saved across ${collections.length} ${collections.length === 1 ? "collection" : "collections"}.`}
          </p>
        </div>
        <NewCollectionForm />
      </header>

      <ul className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4">
        {collections.map((c) => (
          <li key={c.id}>
            <Link href={`/saved/${c.id}`} className="group block rounded-xl border border-border bg-surface p-3 hover:border-accent">
              <Collage posters={c.previewPosters} />
              <div className="mt-3 flex items-baseline justify-between gap-2">
                <h2 className="truncate font-medium group-hover:text-accent">{c.name}</h2>
                <span className="shrink-0 text-xs text-muted">{c.itemCount}</span>
              </div>
              {c.isDefault && <p className="text-xs text-muted">Your default list</p>}
            </Link>
          </li>
        ))}
      </ul>
    </>
  );
}

/** Up to four posters in a 2×2 grid; empty slots show the bookmark mark. */
function Collage({ posters }: { posters: string[] }) {
  const slots = Array.from({ length: 4 }, (_, i) => posters[i]);
  return (
    <div className="grid aspect-square grid-cols-2 gap-1 overflow-hidden rounded-lg bg-surface-2">
      {slots.map((path, i) =>
        isTmdbPath(path) ? (
          <div key={i} className="relative">
            <Image src={tmdbSrc("poster", path)} alt="" fill sizes="120px" className="object-cover" />
          </div>
        ) : (
          <div key={i} className="grid place-items-center bg-surface-2 text-border">
            {i === 0 && posters.length === 0 && <BookmarkIcon className="size-6" />}
          </div>
        ),
      )}
    </div>
  );
}
