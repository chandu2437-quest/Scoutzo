"use server";

import { redirect } from "next/navigation";
import { sessionFetch, problemMessage } from "@/lib/api/session";
import type { Preferences } from "@/lib/api/preferences";

export type PreferencesFormState = { saved?: boolean; error?: string; fieldErrors?: Record<string, string[]> };

/** Same-site paths only (the onboarding "next" comes from the URL). */
function safeNext(value: FormDataEntryValue | null): string {
  const next = typeof value === "string" ? value : "";
  return next.startsWith("/") && !next.startsWith("//") && !next.startsWith("/\\") ? next : "/";
}

/** Saves every list (an unticked group clears it). During onboarding, continues to where the visitor was heading. */
export async function savePreferences(_: PreferencesFormState, form: FormData): Promise<PreferencesFormState> {
  const list = (name: string) => form.getAll(name).map(String);
  const result = await sessionFetch<Preferences>("/api/users/me/preferences", {
    method: "PUT",
    body: {
      interests: list("interests"),
      cuisines: list("cuisines"),
      movieGenres: list("movieGenres"),
      movieLanguages: list("movieLanguages"),
      // Each chip carries a service's ids ("8,1796"); null keeps what's saved when the form didn't show services.
      streamingServices:
        form.get("hasStreamingServices") === "1" ? [...new Set(list("streamingServices").flatMap((v) => v.split(",")))].slice(0, 30) : null,
    },
  });
  if (!result.ok) {
    if (result.status === 401) redirect(`/login?next=${encodeURIComponent("/preferences")}`);
    return { fieldErrors: result.problem?.errors ?? undefined, error: problemMessage(result, "We couldn't save your preferences. Please try again.") };
  }
  if (form.get("onboarding") === "1") redirect(safeNext(form.get("next")));
  return { saved: true };
}
