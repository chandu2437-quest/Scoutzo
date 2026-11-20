import type { Metadata } from "next";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { removeFromCollection } from "@/app/actions/collections";
import { CollectionSettings } from "@/components/collection-forms";
import { ItemCard } from "@/components/item-card";
import { getCurrentUser, sessionFetch, type CollectionDetails } from "@/lib/api/session";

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
            {collection.itemCount} {collection.itemCount === 1 ? "title" : "titles"}
          </p>
        </div>
        {!collection.isDefault && <CollectionSettings id={collection.id} name={collection.name} />}
      </header>

      {items.items.length === 0 ? (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">This collection is empty.</p>
          <Link href="/browse" className="mt-2 inline-block text-sm text-accent hover:underline">
            Find something to save
          </Link>
        </div>
      ) : (
        <ul className="grid grid-cols-2 gap-x-4 gap-y-6 sm:grid-cols-4 lg:grid-cols-6">
          {items.items.map((item) => (
            <li key={`${item.itemType}-${item.itemId}`} className="space-y-2">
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
              <form action={removeFromCollection.bind(null, collection.id, item.itemId)}>
                <button type="submit" className="text-xs text-muted hover:text-danger">
                  Remove
                </button>
              </form>
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
