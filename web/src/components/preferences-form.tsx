"use client";

import Link from "next/link";
import { useActionState, useState } from "react";
import { savePreferences, type PreferencesFormState } from "@/app/actions/preferences";

type Choice = { code: string; name: string };

export type PreferenceGroup = {
  /** Form field name, matching the API (interests, cuisines, movieGenres, movieLanguages). */
  name: "interests" | "cuisines" | "movieGenres" | "movieLanguages" | "streamingServices";
  title: string;
  description: string;
  choices: Choice[];
  selected: string[];
  max: number;
};

/**
 * Tap-to-pick chips in a few groups. Real checkboxes underneath (keyboard and screen readers work as usual); a group
 * stops offering new picks once it reaches its limit. Every group is optional.
 */
export function PreferencesForm({ groups, onboarding, next }: { groups: PreferenceGroup[]; onboarding?: boolean; next?: string }) {
  const [state, action, pending] = useActionState<PreferencesFormState, FormData>(savePreferences, {});
  const [picked, setPicked] = useState<Record<string, string[]>>(() => Object.fromEntries(groups.map((g) => [g.name, g.selected])));
  const [dirty, setDirty] = useState(false);
  const total = Object.values(picked).reduce((n, list) => n + list.length, 0);

  function toggle(group: PreferenceGroup, code: string) {
    setDirty(true);
    setPicked((current) => {
      const list = current[group.name] ?? [];
      if (list.includes(code)) return { ...current, [group.name]: list.filter((c) => c !== code) };
      if (list.length >= group.max) return current;
      return { ...current, [group.name]: [...list, code] };
    });
  }

  return (
    <form action={action} onSubmit={() => setDirty(false)} className="space-y-6">
      {onboarding && <input type="hidden" name="onboarding" value="1" />}
      {next && <input type="hidden" name="next" value={next} />}
      {/* Services are saved only by forms that show them (others leave them as they are). */}
      {groups.some((g) => g.name === "streamingServices") && <input type="hidden" name="hasStreamingServices" value="1" />}

      {groups.map((group) => {
        const list = picked[group.name] ?? [];
        const full = list.length >= group.max;
        const errors = state.fieldErrors?.[group.name];
        return (
          <fieldset key={group.name} className="space-y-3">
            <div className="flex flex-wrap items-baseline justify-between gap-x-3">
              <legend className="text-base font-semibold">{group.title}</legend>
              <span className="text-xs text-muted" aria-live="polite">
                {list.length === 0 ? "Optional" : `${list.length} of up to ${group.max}`}
              </span>
            </div>
            <p className="-mt-2 text-sm text-muted">{group.description}</p>
            {group.choices.length === 0 ? (
              <p className="text-sm text-muted">No choices available right now.</p>
            ) : (
              <div className="flex flex-wrap gap-2">
                {group.choices.map((choice) => {
                  const on = list.includes(choice.code);
                  const disabled = !on && full;
                  return (
                    <label
                      key={choice.code}
                      className={`inline-flex cursor-pointer select-none items-center gap-1.5 rounded-full border px-3 py-1.5 text-sm transition has-[:focus-visible]:outline has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-accent ${
                        on ? "border-accent bg-accent text-accent-fg" : "border-border hover:border-accent"
                      } ${disabled ? "cursor-not-allowed opacity-40 hover:border-border" : ""}`}
                    >
                      <input
                        type="checkbox"
                        name={group.name}
                        value={choice.code}
                        checked={on}
                        disabled={disabled}
                        onChange={() => toggle(group, choice.code)}
                        className="sr-only"
                      />
                      {on && <span aria-hidden>✓</span>}
                      {choice.name}
                    </label>
                  );
                })}
              </div>
            )}
            {errors && <p className="text-xs text-danger">{errors.join(" ")}</p>}
          </fieldset>
        );
      })}

      {state.error && !state.fieldErrors && (
        <p role="alert" className="rounded-lg bg-danger/10 px-3 py-2 text-sm text-danger">
          {state.error}
        </p>
      )}

      <div className="sticky bottom-0 -mx-4 flex flex-wrap items-center gap-3 border-t border-border bg-bg/95 px-4 py-3 backdrop-blur sm:mx-0 sm:rounded-xl sm:border sm:px-4">
        <button type="submit" disabled={pending} className="h-11 rounded-lg bg-accent px-5 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60">
          {pending ? "Saving…" : onboarding ? (total > 0 ? "Save and continue" : "Continue") : "Save preferences"}
        </button>
        {onboarding ? (
          <Link href={next ?? "/"} className="text-sm text-muted underline hover:text-fg">
            Skip for now
          </Link>
        ) : (
          <span className="text-sm text-muted" role="status">
            {state.saved && !dirty ? "Saved. Your suggestions now use these." : total === 0 ? "Nothing picked yet." : ""}
          </span>
        )}
      </div>
    </form>
  );
}
