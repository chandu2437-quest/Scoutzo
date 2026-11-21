import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { PreferencesForm } from "@/components/preferences-form";
import { preferenceGroups } from "@/components/preferences-groups";
import { getMyPreferences, getPreferenceChoices } from "@/lib/api/preferences";
import { getCurrentUser } from "@/lib/api/session";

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
    </div>
  );
}

async function Form() {
  if (!(await getCurrentUser())) redirect("/login?next=/preferences");
  const [choices, saved] = await Promise.all([getPreferenceChoices(), getMyPreferences()]);
  if (!choices) return <p className="text-sm text-muted">Preferences aren&apos;t available right now. Please try again later.</p>;
  return <PreferencesForm groups={preferenceGroups(choices, saved)} />;
}
