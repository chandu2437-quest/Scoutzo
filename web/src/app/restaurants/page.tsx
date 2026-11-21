import type { Metadata } from "next";
import { Suspense } from "react";
import { PlacesBrowser } from "@/components/places-browser";
import { getPlaceKinds } from "@/lib/api/discovery";
import { getMyPreferences } from "@/lib/api/preferences";
import { getCurrentUser } from "@/lib/api/session";
import { getViewerLocation } from "@/lib/location";

export const metadata: Metadata = { title: "Restaurants" };

export default function RestaurantsPage({ searchParams }: { searchParams: Promise<{ q?: string | string[] }> }) {
  return (
    <div className="space-y-3">
      <h1 className="text-2xl font-semibold tracking-tight">Restaurants</h1>
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" />}>
        <Browser searchParams={searchParams} />
      </Suspense>
    </div>
  );
}

async function Browser({ searchParams }: { searchParams: Promise<{ q?: string | string[] }> }) {
  const { q } = await searchParams;
  const query = (Array.isArray(q) ? q[0] : q)?.trim().slice(0, 60) || null;
  const [location, kinds, user] = await Promise.all([getViewerLocation(), getPlaceKinds(), getCurrentUser()]);
  const preferences = user ? await getMyPreferences() : null;
  return (
    <PlacesBrowser
      key={query ?? ""}
      initialQuery={query}
      category="restaurants"
      country={location.country}
      kinds={kinds.cuisines}
      favourites={preferences?.cuisines ?? []}
      signedIn={user !== null}
    />
  );
}
