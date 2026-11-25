import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { PreferencesForm } from "@/components/preferences-form";
import { preferenceGroups } from "@/components/preferences-groups";
import { getProviders } from "@/lib/api/availability";
import { getViewerLocation } from "@/lib/location";
import { getMyPreferences, getPreferenceChoices } from "@/lib/api/preferences";
import { getCurrentUser, sessionFetch } from "@/lib/api/session";
import { RecentSearches, type RecentSearchItem } from "@/components/recent-searches";

export const metadata: Metadata = { title: "Preferences" };

export default function PreferencesPage() {
  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">Preferences</h1>
        <p className="text-sm text-muted">What you like, so ideas and movies fit you. Change them any time; everything is optional.</p>
      </div>
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" />}>
        <Form />
      </Suspense>
      <section aria-labelledby="recent" className="space-y-3 border-t border-border pt-6">
        <div className="space-y-1">
          <h2 id="recent" className="text-lg font-semibold tracking-tight">
            Recent searches
          </h2>
          <p className="text-sm text-muted">
            The last 20 things you searched or opened. Home uses them to suggest food and things to do. Nothing is kept when you&apos;re signed out.
          </p>
        </div>
        <Suspense fallback={<div className="h-24 animate-pulse rounded-xl bg-surface" />}>
          <Recent />
        </Suspense>
      </section>
    </div>
  );
}

async function Form() {
  if (!(await getCurrentUser())) redirect("/login?next=/preferences");
  const { country } = await getViewerLocation();
  const [choices, saved, providers] = await Promise.all([getPreferenceChoices(), getMyPreferences(), getProviders(country)]);
  if (!choices) return <p className="text-sm text-muted">Preferences aren&apos;t available right now. Please try again later.</p>;
  return <PreferencesForm groups={preferenceGroups(choices, saved, providers)} />;
}

async function Recent() {
  const result = await sessionFetch<{ items: RecentSearchItem[] }>("/api/users/me/recent-searches");
  return <RecentSearches items={result.ok ? result.data.items : []} />;
}
