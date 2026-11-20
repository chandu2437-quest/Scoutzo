import type { Metadata } from "next";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { removeFromCollection } from "@/app/actions/collections";
import { CollectionSettings } from "@/components/collection-forms";
import { ExperienceCard } from "@/components/experience-card";
import { ItemCard } from "@/components/item-card";
import { getCurrentUser, sessionFetch, type CollectionDetails, type SavedItem } from "@/lib/api/session";

export const metadata: Metadata = { title: "Collection" };

export default function CollectionPage(props: PageProps<"/saved/[id]">) {
  return (
    <div className="space-y-6">
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading collection" />}>
        <Collection params={props.params} />
      </Suspense>
    </div>
  );
}

async function Collection({ params }: Pick<PageProps<"/saved/[id]">, "params">) {
  const { id } = await params;
  if (!(await getCurrentUser())) redirect(`/login?next=/saved/${id}`);
  const result = await sessionFetch<CollectionDetails>(`/api/collections/${encodeURIComponent(id)}?pageSize=100`);
  if (!result.ok) notFound();
  const { collection, items } = result.data;
  const experiences = items.items.filter((i) => i.itemType === "experience");
  const titles = items.items.filter((i) => i.itemType === "title");

  return (
    <>
      <nav className="text-sm text-muted">
        <Link href="/saved" className="hover:text-accent">
          ← Saved
        </Link>
      </nav>
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">{collection.name}</h1>
          <p className="mt-1 text-sm text-muted">
            {collection.itemCount} saved {collection.itemCount === 1 ? "item" : "items"}
          </p>
        </div>
        {!collection.isDefault && <CollectionSettings id={collection.id} name={collection.name} />}
      </header>

      {items.items.length === 0 ? (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">This collection is empty.</p>
          <p className="mt-2 text-sm">
            <Link href="/" className="text-accent hover:underline">
              Find an idea
            </Link>{" "}
            <span className="text-muted">or</span>{" "}
            <Link href="/browse" className="text-accent hover:underline">
              a title
            </Link>{" "}
            <span className="text-muted">to save</span>
          </p>
        </div>
      ) : (
        <>
          {experiences.length > 0 && (
            <section aria-label="Saved ideas" className="space-y-3">
              {titles.length > 0 && <h2 className="text-lg font-semibold tracking-tight">Ideas</h2>}
              <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
                {experiences.map((item) => (
                  <li key={item.itemId} className="space-y-2">
                    {item.available ? (
                      <ExperienceCard
                        experience={{ id: item.itemId, title: item.title ?? "", summary: item.summary ?? "", occasions: [], categories: [] }}
                      />
                    ) : (
                      <div className="grid h-40 place-items-center rounded-xl border border-dashed border-border p-3 text-center text-xs text-muted">
                        This idea is no longer available.
                      </div>
                    )}
                    <RemoveButton collectionId={collection.id} item={item} />
                  </li>
                ))}
              </ul>
            </section>
          )}
          {titles.length > 0 && (
            <section aria-label="Saved titles" className="space-y-3">
              {experiences.length > 0 && <h2 className="text-lg font-semibold tracking-tight">Movies &amp; series</h2>}
              <ul className="grid grid-cols-2 gap-x-4 gap-y-6 sm:grid-cols-4 lg:grid-cols-6">
                {titles.map((item) => (
                  <li key={item.itemId} className="space-y-2">
                    {item.available ? (
                      <ItemCard
                        item={{
                          id: item.itemId,
                          kind: item.kind ?? "movie",
                          title: item.title ?? "",
                          originalTitle: item.title ?? "",
                          originalLanguage: item.originalLanguage ?? "",
                          releaseYear: item.releaseYear ?? null,
                          posterPath: item.posterPath ?? null,
                          voteAverage: item.voteAverage ?? 0,
                          genres: [],
                        }}
                      />
                    ) : (
                      <div className="grid aspect-[2/3] place-items-center rounded-lg border border-dashed border-border p-3 text-center text-xs text-muted">
                        This title is no longer available.
                      </div>
                    )}
                    <RemoveButton collectionId={collection.id} item={item} />
                  </li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}
    </>
  );
}

function RemoveButton({ collectionId, item }: { collectionId: string; item: SavedItem }) {
  return (
    <form action={removeFromCollection.bind(null, collectionId, { type: item.itemType, id: item.itemId })}>
      <button type="submit" className="text-xs text-muted hover:text-danger">
        Remove
      </button>
    </form>
  );
}
