import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { LogoMark } from "@/components/logo";
import { PreferencesForm } from "@/components/preferences-form";
import { preferenceGroups } from "@/components/preferences-groups";
import { getProviders } from "@/lib/api/availability";
import { getViewerLocation } from "@/lib/location";
import { getMyPreferences, getPreferenceChoices } from "@/lib/api/preferences";
import { getCurrentUser } from "@/lib/api/session";

export const metadata: Metadata = { title: "Welcome" };

/** Shown once, right after sign-up: a quick, skippable pass at preferences, then on to where the visitor was going. */
export default function WelcomePage(props: PageProps<"/welcome">) {
  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" />}>
        <Welcome searchParams={props.searchParams} />
      </Suspense>
    </div>
  );
}

async function Welcome({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const params = await searchParams;
  const next = typeof params.next === "string" && params.next.startsWith("/") && !params.next.startsWith("//") ? params.next : "/";
  const user = await getCurrentUser();
  if (!user) redirect(`/login?next=${encodeURIComponent(next)}`);

  const { country } = await getViewerLocation();
  const [choices, saved, providers] = await Promise.all([getPreferenceChoices(), getMyPreferences(), getProviders(country)]);
  if (!choices) redirect(next);

  return (
    <>
      <div className="space-y-2">
        <LogoMark className="size-9 text-accent" />
        <h1 className="text-2xl font-semibold tracking-tight">Welcome, {user.firstName ?? user.displayName}!</h1>
        <p className="text-sm text-muted">
          Tell us what you like and we&apos;ll tailor ideas and movies to you. Pick as many or as few as you want, or skip; you can change them later in
          Preferences.
        </p>
      </div>
      <PreferencesForm groups={preferenceGroups(choices, saved, providers)} onboarding next={next} />
    </>
  );
}
