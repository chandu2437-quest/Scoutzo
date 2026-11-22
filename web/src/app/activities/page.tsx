import type { Metadata } from "next";
import { Suspense } from "react";
import { PlacesBrowser } from "@/components/places-browser";
import { getPlaceKinds } from "@/lib/api/discovery";
import { getViewerLocation } from "@/lib/location";

export const metadata: Metadata = { title: "Activities" };

export default function ActivitiesPage({ searchParams }: { searchParams: Promise<{ q?: string | string[] }> }) {
  return (
    <div className="space-y-3">
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" />}>
        <Browser searchParams={searchParams} />
      </Suspense>
    </div>
  );
}

async function Browser({ searchParams }: { searchParams: Promise<{ q?: string | string[] }> }) {
  const { q } = await searchParams;
  const query = (Array.isArray(q) ? q[0] : q)?.trim().slice(0, 60) || null;
  const [location, kinds] = await Promise.all([getViewerLocation(), getPlaceKinds()]);
  return (
    <PlacesBrowser
      key={query ?? ""}
      initialQuery={query}
      category="activities"
      country={location.country}
      kinds={kinds.activities}
    />
  );
}
