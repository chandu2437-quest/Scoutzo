"use client";

import { track } from "@/components/usage-tracker";
import Image from "next/image";
import { useRouter } from "next/navigation";
import {
  useCallback,
  useEffect,
  useReducer,
  useRef,
  useState,
  useTransition,
} from "react";
import { saveBuilderPlan } from "@/app/actions/plan-builder";
import {
  builderReducer,
  contentOf,
  emptyDraft,
  groupCost,
  MaxItems,
  MaxPeople,
  minutesOf,
  missingFor,
  parseDraft,
  saveErrors,
  stepMinutes,
  summarize,
  timeOf,
  type BuilderDraft,
  type BuilderItem,
  type CostBasis,
  type Overlap,
} from "@/lib/plan-builder";
import { handoffKey } from "@/lib/experience-plan";
import { dayLabel } from "@/lib/trip-itinerary";
import { instantiate, startFor, type PlanTemplate } from "@/lib/plan-templates";
import { isTmdbPath, tmdbSrc } from "../poster";
import { duration, SummaryFacts } from "./summary-panel";
import { AddToCalendar } from "../add-to-calendar";
import { PlanScheduleDialog } from "../plan-schedule-dialog";
import { TemplateDialog, TemplateStarter } from "./templates";
import {
  categories,
  PickerSheet,
  type PickerCategory,
  type PickerTarget,
} from "./picker";

const storageKey = "scoutzo-plan-draft";
/** Local drafts are kept for 30 days on this device (spec §7). */
const maxAgeMs = 30 * 24 * 60 * 60 * 1000;

const kindIcon: Record<BuilderItem["kind"], string> = {
  restaurant: "🍽",
  activity: "🎯",
  movie: "🎬",
  idea: "✦",
  custom: "✎",
};

/** New drafts share one slot; unsaved edits to a saved plan are kept per plan. */
function keyFor(planId: string | null) {
  return planId ? `scoutzo-plan-edit-${planId}` : storageKey;
}

function readStored(key: string): BuilderDraft | null {
  try {
    const raw = localStorage.getItem(key);
    if (!raw) return null;
    const draft = parseDraft(JSON.parse(raw));
    return draft && Date.now() - draft.updatedAt < maxAgeMs ? draft : null;
  } catch {
    return null;
  }
}

/** Saved on this device; place photos are left out (Google content isn't stored). */
function writeStored(key: string, draft: BuilderDraft) {
  try {
    const items = draft.items.map((i) =>
      i.image?.type === "place" ? { ...i, image: null } : i,
    );
    localStorage.setItem(key, JSON.stringify({ ...draft, items }));
  } catch {
    // Storage blocked or full: the draft still works in this tab.
  }
}

/** The itinerary an idea page left for this page, removed as it's read so it's used once. */
function takeHandoff(): BuilderDraft | null {
  try {
    const raw = localStorage.getItem(handoffKey);
    localStorage.removeItem(handoffKey);
    return raw ? parseDraft(JSON.parse(raw)) : null;
  } catch {
    return null;
  }
}

function clearStored(key: string) {
  try {
    localStorage.removeItem(key);
  } catch {}
}

function money(amount: number, currency: string) {
  return new Intl.NumberFormat(currency === "INR" ? "en-IN" : "en-US", {
    style: "currency",
    currency,
    maximumFractionDigits: 0,
  }).format(amount);
}

function clock(time: string) {
  const [h, m] = time.split(":").map(Number);
  const suffix = h < 12 ? "am" : "pm";
  const hour = h % 12 || 12;
  return m
    ? `${hour}:${String(m).padStart(2, "0")} ${suffix}`
    : `${hour} ${suffix}`;
}

/**
 * /plans/new (Plan Builder spec v4 §2–8): name and preferences on top, then on wide screens three columns: "Add to plan"
 * categories, the itinerary, and a sticky summary. Phones get the editor with a picker sheet and a sticky "Review plan" footer.
 * The draft lives on this device until saved; an incomplete draft (no date, venues still to choose) is fine to save.
 */
export function PlanBuilder({
  signedIn,
  currency,
  initial = null,
  autoImport = false,
  seed = null,
  handoff = false,
}: {
  /** A copy of a shared plan to start from ("Make this plan mine"). */
  seed?: BuilderDraft | null;
  /** An itinerary from an idea page, left on this device under `handoffKey` (read once). */
  handoff?: boolean;
  signedIn: boolean;
  currency: string;
  /** Edit mode: the saved plan as a draft (with its id and version). */
  initial?: BuilderDraft | null;
  /** Back from signing in: save the draft on this device to the account once. */
  autoImport?: boolean;
}) {
  const router = useRouter();
  const editing = !!initial?.planId;
  const key = keyFor(initial?.planId ?? null);
  const [draft, dispatch] = useReducer(
    builderReducer,
    initial,
    (i) => i ?? emptyDraft(),
  );
  const [saved, setSaved] = useState(() =>
    initial ? contentOf(initial) : null,
  );
  const [loaded, setLoaded] = useState(false);
  const [picker, setPicker] = useState<{
    category: PickerCategory;
    target: PickerTarget;
  } | null>(null);
  const [review, setReview] = useState(false);
  /** The saved plan being scheduled (Save & schedule saves first, then asks to confirm). */
  const [scheduling, setScheduling] = useState<string | null>(null);
  // The whole draft before a template replaced the steps, for Undo.
  const [replaced, setReplaced] = useState<BuilderDraft | null>(null);
  const [templates, setTemplates] = useState(false);
  const [undo, setUndo] = useState<{ item: BuilderItem; index: number } | null>(
    null,
  );
  const [announce, setAnnounce] = useState("");
  const [error, setError] = useState<{ text: string; field?: string } | null>(
    null,
  );
  const [conflict, setConflict] = useState(false);
  const [saving, start] = useTransition();
  const dateRef = useRef<HTMLInputElement>(null);
  const imported = useRef(false);
  // A copy of a shared plan arrived while another draft was in progress here: ask before replacing it.
  const [earlier, setEarlier] = useState<BuilderDraft | null>(null);
  /** Where a draft that just arrived came from: a shared plan's copy or a generated itinerary. */
  const [copied, setCopied] = useState<"shared" | "itinerary" | null>(null);
  const dirty = editing && saved !== null && contentOf(draft) !== saved;

  // Recover work from this device: a new draft (after a refresh or signing in), or unsaved edits to this same version of
  // a saved plan (edits made against an older version are dropped rather than applied over newer changes).
  useEffect(() => {
    // Browser storage only exists after hydration, so the draft is loaded here, once.
    /* eslint-disable react-hooks/set-state-in-effect */
    const stored = readStored(key);
    const handed = handoff && !seed ? takeHandoff() : null;
    const incoming = seed ?? handed;
    if (incoming) {
      dispatch({ type: "load", draft: incoming });
      setCopied(seed ? "shared" : "itinerary");
      if (stored && (stored.items.length > 0 || stored.name.trim()))
        setEarlier(stored);
      // Drop ?from= / ?handoff= so a refresh continues this draft instead of starting it again.
      router.replace("/plans/new");
    } else if (stored && (!editing || stored.etag === initial?.etag))
      dispatch({ type: "load", draft: stored });
    else if (stored) clearStored(key);
    setLoaded(true);
    /* eslint-enable react-hooks/set-state-in-effect */
    // Runs once on mount; `seed` and `router` don't change while the page is open.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, editing, initial?.etag]);
  // Keep work on this device, 500 ms after the last change (edits only while they differ from what's saved).
  useEffect(() => {
    if (!loaded || earlier) return; // never overwrite an earlier draft before the person chooses
    const t = setTimeout(() => {
      if (!editing) writeStored(key, draft);
      else if (dirty) writeStored(key, draft);
      else clearStored(key);
    }, 500);
    return () => clearTimeout(t);
  }, [draft, loaded, key, editing, dirty, earlier]);
  useEffect(() => {
    if (!undo) return;
    const t = setTimeout(() => setUndo(null), 8000);
    return () => clearTimeout(t);
  }, [undo]);
  useEffect(() => {
    if (!replaced) return;
    const t = setTimeout(() => setReplaced(null), 8000);
    return () => clearTimeout(t);
  }, [replaced]);

  const summary = summarize(draft);
  const openPicker = useCallback(
    (category: PickerCategory, target: PickerTarget = null) =>
      setPicker({ category, target }),
    [],
  );
  const closePicker = useCallback(() => setPicker(null), []);

  const remove = (item: BuilderItem) => {
    setUndo({ item, index: draft.items.findIndex((i) => i.key === item.key) });
    dispatch({ type: "remove", key: item.key });
    setAnnounce(`Removed ${item.title}`);
  };
  /** Adds a template's placeholders (after the steps, or in place of them with Undo for 8 seconds). */
  const applyTemplate = (t: PlanTemplate, mode: "append" | "replace") => {
    setTemplates(false);
    if (mode === "replace" && draft.items.length > 0) setReplaced(draft);
    dispatch({
      type: "template",
      items: instantiate(
        t,
        startFor(draft.items, draft.date ? draft.time : "", mode),
      ),
      mode,
      people: t.people,
      name: t.id.startsWith("idea:") ? null : t.title,
    });
    setAnnounce(
      `${mode === "replace" ? "Replaced the steps with" : "Added"} ${t.title}: ${t.steps.length} steps`,
    );
  };
  const move = (item: BuilderItem, by: -1 | 1) => {
    dispatch({ type: "move", key: item.key, by });
    setAnnounce(`Moved ${item.title} ${by < 0 ? "up" : "down"}`);
  };

  const save = useCallback(
    (schedule: boolean, overwrite = false) => {
      setError(null);
      const problem = saveErrors(draft, schedule)[0];
      if (problem) {
        setError(problem);
        if (problem.field === "date") {
          setReview(false);
          dateRef.current?.focus();
        }
        return;
      }
      start(async () => {
        if (!editing) writeStored(key, draft);
        const result = await saveBuilderPlan(draft, schedule, overwrite);
        if (result.ok) {
          clearStored(key);
          setConflict(false);
          setSaved(contentOf(draft));
          setAnnounce("Saved");
          track("plan_saved", "builder");
          if (schedule) {
            setReview(false);
            setScheduling(result.planId);
            return;
          }
          router.push(`/plans/${result.planId}`);
          router.refresh();
        } else if ("signedOut" in result) {
          router.push(
            `/login?next=${encodeURIComponent("/plans/new?import=1")}&plan=1`,
          );
        } else if ("conflict" in result) {
          setConflict(true);
          setError({ text: result.error });
        } else {
          setError({ text: result.error, field: result.field });
        }
      });
    },
    [draft, editing, key, router],
  );

  // Back from signing in with a draft on this device: save it to the account once. The draft id makes a repeat harmless.
  useEffect(() => {
    if (!loaded || !autoImport || editing || imported.current) return;
    imported.current = true;
    // A one-time save to the server (guarded by the ref), not derived state.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    if (signedIn && (draft.items.length > 0 || draft.name.trim())) save(false);
    else router.replace("/plans/new");
  }, [
    loaded,
    autoImport,
    editing,
    signedIn,
    draft.items.length,
    draft.name,
    save,
    router,
  ]);

  const summaryCard = (
    <PlanSummary
      draft={draft}
      summary={summary}
      currency={currency}
      signedIn={signedIn}
      saving={saving}
      error={error}
      onSave={(schedule) => save(schedule)}
      editing={editing}
      dirty={dirty}
      conflict={conflict}
      onOverwrite={() => save(false, true)}
      onReload={() => {
        clearStored(key);
        window.location.reload();
      }}
      onDiscard={() => {
        if (initial && confirm("Discard your changes to this plan?")) {
          clearStored(key);
          dispatch({ type: "load", draft: initial });
          setError(null);
        }
      }}
      onChoose={(itemKey) => {
        const item = draft.items.find((i) => i.key === itemKey);
        if (item)
          openPicker(
            item.kind === "movie"
              ? "movies"
              : item.kind === "activity"
                ? "activities"
                : "restaurants",
            { item },
          );
      }}
      onReset={() => {
        if (
          draft.items.length === 0 ||
          confirm("Start over? This clears the plan on this device.")
        ) {
          dispatch({ type: "reset" });
          clearStored(key);
        }
      }}
    />
  );

  return (
    <div className="mx-auto w-full max-w-[1440px] space-y-4 pb-24 lg:pb-0">
      <p role="status" aria-live="polite" className="sr-only">
        {announce}
      </p>
      {earlier && (
        <div
          role="alert"
          className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-accent/40 bg-accent/10 p-3 text-sm"
        >
          <span>
            You already had a plan in progress on this device
            {earlier.name.trim() ? ` (“${earlier.name.trim()}”)` : ""}. Use the
            {copied === "itinerary" ? " new itinerary" : " copy"} instead?
          </span>
          <span className="flex gap-2">
            <button
              type="button"
              onClick={() => setEarlier(null)}
              className="h-11 rounded-lg bg-accent px-3 font-semibold text-accent-fg"
            >
              {copied === "itinerary" ? "Use the itinerary" : "Use the copy"}
            </button>
            <button
              type="button"
              onClick={() => {
                dispatch({ type: "load", draft: earlier });
                setEarlier(null);
                setCopied(null);
              }}
              className="h-11 rounded-lg border border-border px-3 font-semibold"
            >
              Keep my earlier plan
            </button>
          </span>
        </div>
      )}
      {copied === "itinerary" && !earlier && (
        <div
          role="status"
          className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-surface p-3 text-sm"
        >
          <span>
            Your itinerary is ready to customise: add costs, notes or more stops, then save it.
            {signedIn ? "" : " Saving asks you to sign in, and keeps this draft."}
          </span>
          <button
            type="button"
            onClick={() => setCopied(null)}
            className="h-11 rounded-lg px-3 text-muted hover:text-fg"
          >
            OK
          </button>
        </div>
      )}
      {copied === "shared" && !earlier && (
        <div
          role="status"
          className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-surface p-3 text-sm"
        >
          <span>
            Copied from a shared plan. This is your own copy: change anything,
            the original stays as it is.
            {draft.date && " Keep the same date?"}
          </span>
          <span className="flex gap-2">
            {draft.date && (
              <button
                type="button"
                onClick={() =>
                  dispatch({ type: "set", field: "date", value: "" })
                }
                className="h-11 rounded-lg border border-border px-3 font-semibold"
              >
                Clear the date
              </button>
            )}
            <button
              type="button"
              onClick={() => setCopied(null)}
              className="h-11 rounded-lg px-3 text-muted hover:text-fg"
            >
              {draft.date ? "Keep it" : "OK"}
            </button>
          </span>
        </div>
      )}
      <header className="space-y-3">
        <div className="flex flex-wrap items-baseline justify-between gap-2">
          <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">
            {editing ? "Edit plan" : "Create your plan"}
          </h1>
          <span className="text-xs text-muted" aria-live="polite">
            {!loaded
              ? ""
              : saving
                ? "Saving…"
                : editing
                  ? dirty
                    ? "Unsaved changes (kept on this device)"
                    : "All changes saved"
                  : "Draft saved on this device"}
          </span>
        </div>
        <input
          value={draft.name}
          onChange={(e) =>
            dispatch({ type: "set", field: "name", value: e.target.value })
          }
          maxLength={120}
          placeholder="Name your plan (optional), e.g. Saturday evening"
          aria-label="Plan name"
          className="h-12 w-full rounded-xl border border-border bg-surface px-4 text-base outline-none focus:border-accent"
        />
        <Preferences
          draft={draft}
          dispatch={dispatch}
          currency={currency}
          dateRef={dateRef}
          dateError={error?.field === "date" ? error.text : null}
        />
      </header>

      <div className="grid gap-5 lg:grid-cols-[minmax(0,1fr)_300px] xl:grid-cols-[240px_minmax(0,1fr)_320px] xl:gap-6">
        {/* Wide screens: the categories as a column. */}
        <aside className="hidden xl:block">
          <div className="sticky top-[88px] space-y-2 rounded-2xl border border-border bg-surface p-4">
            <h2 className="pb-1 text-base font-semibold">Add to plan</h2>
            {categories.map((c) => (
              <button
                key={c.code}
                type="button"
                onClick={() => openPicker(c.code)}
                className="flex h-11 w-full items-center gap-2 rounded-lg border border-border px-3 text-left text-sm hover:border-accent"
              >
                <span aria-hidden>{c.icon}</span>
                <span className="flex-1">{c.label}</span>
                {c.soon ? (
                  <span className="text-[11px] text-muted">Soon</span>
                ) : (
                  <span aria-hidden>+</span>
                )}
              </button>
            ))}
          </div>
        </aside>

        <section
          aria-labelledby="itinerary-heading"
          className="min-w-0 space-y-3 rounded-2xl border border-border bg-surface p-4 sm:p-5"
        >
          <div className="flex items-center justify-between gap-3">
            <h2 id="itinerary-heading" className="text-lg font-semibold">
              Your itinerary
            </h2>
            <span className="flex items-center gap-3 text-xs text-muted">
              {draft.items.length > 0 && draft.items.length < MaxItems && (
                <button
                  type="button"
                  onClick={() => setTemplates(true)}
                  className="h-9 text-[13px] font-semibold text-accent hover:underline"
                >
                  Templates
                </button>
              )}
              <span>
                {draft.items.length}{" "}
                {draft.items.length === 1 ? "activity" : "activities"}
              </span>
            </span>
          </div>
          {draft.items.length === 0 && (
            <div className="space-y-3 rounded-xl border border-dashed border-border p-5 text-center">
              <p className="text-sm text-muted">
                Start with anything: a place, a movie, or just “Dinner” and
                choose the place later.
              </p>
              <div className="flex flex-wrap justify-center gap-2">
                {categories
                  .filter((c) =>
                    ["restaurants", "movies", "activities"].includes(c.code),
                  )
                  .map((c) => (
                    <button
                      key={c.code}
                      type="button"
                      onClick={() => openPicker(c.code)}
                      className="h-11 rounded-full border border-border px-4 text-sm hover:border-accent"
                    >
                      {c.icon} {c.label}
                    </button>
                  ))}
              </div>
              <TemplateStarter onPick={(t) => applyTemplate(t, "append")} />
            </div>
          )}
          <ol className="space-y-3">
            {draft.items.map((item, n) => (
              <ItemCard
                key={item.key}
                item={item}
                people={draft.people}
                overlap={
                  summary.overlaps.find((o) => o.key === item.key) ?? null
                }
                first={n === 0}
                last={n === draft.items.length - 1}
                hasDate={!!draft.date}
                currency={currency}
                onChange={(patch) =>
                  dispatch({ type: "update", key: item.key, patch })
                }
                onMove={(by) => move(item, by)}
                onRemove={() => remove(item)}
                onChoose={() =>
                  openPicker(
                    item.kind === "movie"
                      ? "movies"
                      : item.kind === "activity"
                        ? "activities"
                        : "restaurants",
                    { item },
                  )
                }
              />
            ))}
          </ol>
          {draft.items.length < MaxItems ? (
            <button
              type="button"
              onClick={() => openPicker("restaurants")}
              className="flex h-12 w-full items-center justify-center rounded-xl border border-dashed border-accent/60 text-sm font-semibold text-accent hover:bg-accent/10"
            >
              + Add {draft.items.length ? "another " : "an "}activity
            </button>
          ) : (
            <p className="text-sm text-muted">
              A plan can have up to {MaxItems} activities.
            </p>
          )}
        </section>

        {/* Summary: sticky column on wide screens; on phones it opens from the footer. */}
        <aside className="hidden lg:block">
          <div className="sticky top-[88px]">{summaryCard}</div>
        </aside>
      </div>

      {/* Phones and tablets: sticky footer → review sheet. */}
      <div
        className="fixed inset-x-0 bottom-0 z-30 border-t border-border bg-bg/95 px-4 pt-3 backdrop-blur lg:hidden"
        style={{ paddingBottom: "calc(0.75rem + env(safe-area-inset-bottom))" }}
      >
        <button
          type="button"
          onClick={() => setReview(true)}
          className="flex h-12 w-full items-center justify-between rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg"
        >
          <span>Review plan</span>
          <span>
            {draft.items.length} {draft.items.length === 1 ? "item" : "items"} →
          </span>
        </button>
      </div>
      {review && (
        <div
          className="fixed inset-0 z-40 flex items-end bg-black/40 lg:hidden"
          onClick={() => setReview(false)}
        >
          <div
            role="dialog"
            aria-modal="true"
            aria-label="Review plan"
            onClick={(e) => e.stopPropagation()}
            className="max-h-[90dvh] w-full overflow-y-auto rounded-t-2xl bg-bg p-4"
            style={{
              paddingBottom: "calc(1rem + env(safe-area-inset-bottom))",
            }}
          >
            <div className="mb-2 flex items-center justify-between">
              <h2 className="text-lg font-semibold">Review plan</h2>
              <button
                type="button"
                onClick={() => setReview(false)}
                aria-label="Close"
                className="grid size-11 place-items-center rounded-full text-lg text-muted"
              >
                ×
              </button>
            </div>
            {summaryCard}
          </div>
        </div>
      )}

      {templates && (
        <TemplateDialog
          stepCount={draft.items.length}
          onApply={applyTemplate}
          onClose={() => setTemplates(false)}
        />
      )}
      {replaced && !undo && (
        <div
          role="status"
          className="fixed inset-x-4 bottom-24 z-50 mx-auto flex max-w-md items-center justify-between gap-3 rounded-xl bg-fg px-4 py-3 text-sm text-bg shadow-xl lg:bottom-6"
        >
          <span className="truncate">Replaced your steps</span>
          <button
            type="button"
            onClick={() => {
              dispatch({ type: "load", draft: replaced });
              setAnnounce("Restored your steps");
              setReplaced(null);
            }}
            className="h-9 shrink-0 rounded-lg px-3 font-semibold text-accent hover:bg-white/10"
          >
            Undo
          </button>
        </div>
      )}
      {undo && (
        <div
          role="status"
          className="fixed inset-x-4 bottom-24 z-50 mx-auto flex max-w-md items-center justify-between gap-3 rounded-xl bg-fg px-4 py-3 text-sm text-bg shadow-xl lg:bottom-6"
        >
          <span className="truncate">Removed “{undo.item.title}”</span>
          <button
            type="button"
            onClick={() => {
              dispatch({ type: "restore", item: undo.item, index: undo.index });
              setAnnounce(`Restored ${undo.item.title}`);
              setUndo(null);
            }}
            className="h-9 shrink-0 rounded-lg px-3 font-semibold text-accent hover:bg-white/10"
          >
            Undo
          </button>
        </div>
      )}

      {picker && (
        <PickerSheet
          category={picker.category}
          setCategory={(category) =>
            setPicker((p) => (p ? { ...p, category } : p))
          }
          target={picker.target}
          area={draft.area.trim() || null}
          signedIn={signedIn}
          onAdd={(item) => {
            dispatch({
              type: "add",
              item: draft.date ? item : { ...item, time: null },
            });
            setAnnounce(`Added ${item.title}`);
          }}
          onFill={(key, patch) => dispatch({ type: "update", key, patch })}
          onClose={closePicker}
        />
      )}
      {scheduling && (
        <PlanScheduleDialog
          planId={scheduling}
          currency={currency}
          // Saved either way: closing leaves it a draft on its plan page.
          onClose={() => {
            router.push(`/plans/${scheduling}`);
            router.refresh();
          }}
          onScheduled={() => {
            router.push(`/plans/${scheduling}`);
            router.refresh();
          }}
          onFixDate={() => router.push(`/plans/${scheduling}`)}
        />
      )}
    </div>
  );
}

function Preferences({
  draft,
  dispatch,
  currency,
  dateRef,
  dateError,
}: {
  draft: BuilderDraft;
  dispatch: React.Dispatch<Parameters<typeof builderReducer>[1]>;
  currency: string;
  dateRef: React.RefObject<HTMLInputElement | null>;
  dateError: string | null;
}) {
  const field =
    "h-11 rounded-lg border border-border bg-surface px-3 text-sm outline-none focus:border-accent";
  const symbol = currency === "INR" ? "₹" : currency === "USD" ? "$" : currency;
  return (
    <div className="flex flex-wrap items-end gap-2 sm:gap-3">
      <label className="flex flex-col gap-1 text-xs text-muted">
        Date
        <input
          ref={dateRef}
          type="date"
          value={draft.date}
          onChange={(e) =>
            dispatch({ type: "set", field: "date", value: e.target.value })
          }
          aria-invalid={!!dateError}
          aria-describedby={dateError ? "date-error" : undefined}
          className={`${field} w-40 text-fg ${dateError ? "border-danger" : ""}`}
        />
      </label>
      <label className="flex flex-col gap-1 text-xs text-muted">
        Starts
        <input
          type="time"
          value={draft.time}
          disabled={!draft.date}
          onChange={(e) =>
            dispatch({ type: "set", field: "time", value: e.target.value })
          }
          className={`${field} w-32 text-fg disabled:opacity-50`}
        />
      </label>
      <label className="flex flex-col gap-1 text-xs text-muted">
        Ends
        <input
          type="time"
          value={draft.endTime}
          disabled={!draft.date || !draft.time}
          onChange={(e) =>
            dispatch({ type: "set", field: "endTime", value: e.target.value })
          }
          className={`${field} w-32 text-fg disabled:opacity-50`}
        />
      </label>
      <div className="flex flex-col gap-1 text-xs text-muted">
        <span id="people-label">People</span>
        <div
          role="group"
          aria-labelledby="people-label"
          className="flex h-11 items-center rounded-lg border border-border bg-surface"
        >
          <button
            type="button"
            aria-label="Fewer people"
            disabled={draft.people <= 1}
            onClick={() =>
              dispatch({ type: "people", value: draft.people - 1 })
            }
            className="grid h-full w-11 place-items-center text-lg text-fg disabled:opacity-40"
          >
            −
          </button>
          <span
            className="w-8 text-center text-sm font-semibold text-fg tabular-nums"
            aria-live="polite"
          >
            {draft.people}
          </span>
          <button
            type="button"
            aria-label="More people"
            disabled={draft.people >= MaxPeople}
            onClick={() =>
              dispatch({ type: "people", value: draft.people + 1 })
            }
            className="grid h-full w-11 place-items-center text-lg text-fg disabled:opacity-40"
          >
            +
          </button>
        </div>
      </div>
      <label className="flex flex-col gap-1 text-xs text-muted">
        Budget (total)
        <span className="relative">
          <span className="pointer-events-none absolute top-1/2 left-3 -translate-y-1/2 text-sm text-muted">
            {symbol}
          </span>
          <input
            inputMode="decimal"
            value={draft.budget}
            onChange={(e) =>
              dispatch({
                type: "set",
                field: "budget",
                value: e.target.value.replace(/[^\d.]/g, ""),
              })
            }
            placeholder="Optional"
            className={`${field} w-32 pl-7 text-fg`}
          />
        </span>
      </label>
      <label className="flex min-w-40 flex-1 flex-col gap-1 text-xs text-muted">
        Area
        <input
          value={draft.area}
          maxLength={100}
          onChange={(e) =>
            dispatch({ type: "set", field: "area", value: e.target.value })
          }
          placeholder="e.g. Gachibowli (optional)"
          className={`${field} w-full text-fg`}
        />
      </label>
      {dateError && (
        <p id="date-error" role="alert" className="w-full text-sm text-danger">
          {dateError}
        </p>
      )}
      {!draft.date && (
        <p className="w-full text-xs text-muted">
          Times can be set once the plan has a date.
        </p>
      )}
      <details className="w-full" open={!!draft.notes}>
        <summary className="inline-flex h-9 cursor-pointer items-center text-sm text-accent">
          Notes for the plan
        </summary>
        <textarea
          value={draft.notes}
          onChange={(e) =>
            dispatch({ type: "set", field: "notes", value: e.target.value })
          }
          maxLength={1000}
          rows={2}
          placeholder="Anything to remember (only you see these)"
          aria-label="Notes for the plan"
          className="mt-1 w-full rounded-lg border border-border bg-surface px-3 py-2 text-sm outline-none focus:border-accent"
        />
      </details>
    </div>
  );
}

function Thumb({ item }: { item: BuilderItem }) {
  const img = item.image;
  return (
    <span className="relative grid h-12 w-16 shrink-0 place-items-center overflow-hidden rounded-lg bg-surface-2 text-xl sm:h-[72px] sm:w-24">
      {img?.type === "poster" && isTmdbPath(img.value) ? (
        <Image
          src={tmdbSrc("poster", img.value)}
          alt=""
          fill
          sizes="96px"
          className="object-cover"
        />
      ) : img?.type === "place" ? (
        <Image
          src={`/place-photo?name=${encodeURIComponent(img.value)}`}
          alt=""
          fill
          sizes="96px"
          className="object-cover"
        />
      ) : img?.type === "url" ? (
        <Image
          src={img.value}
          alt=""
          fill
          sizes="96px"
          className="object-cover"
        />
      ) : (
        <span aria-hidden>{kindIcon[item.kind]}</span>
      )}
    </span>
  );
}

function ItemCard({
  item,
  people,
  overlap,
  first,
  last,
  hasDate,
  currency,
  onChange,
  onMove,
  onRemove,
  onChoose,
}: {
  item: BuilderItem;
  people: number;
  overlap: Overlap | null;
  first: boolean;
  last: boolean;
  hasDate: boolean;
  currency: string;
  onChange: (patch: Partial<BuilderItem>) => void;
  onMove: (by: -1 | 1) => void;
  onRemove: () => void;
  onChoose: () => void;
}) {
  const [editing, setEditing] = useState(false);
  const missing = missingFor(item);
  const venue =
    item.place?.name && item.place.name !== item.title ? item.place.name : null;
  const icon =
    "grid size-11 place-items-center rounded-lg text-muted hover:bg-surface-2 hover:text-fg disabled:opacity-30";
  return (
    <li className="rounded-xl border border-border bg-bg p-3 sm:p-4">
      {/* Phones: the step's buttons get their own row under it, so the text keeps its width. */}
      <div className="flex flex-wrap gap-x-3 gap-y-1 sm:flex-nowrap">
        <Thumb item={item} />
        <div className="min-w-0 flex-1">
          <p className="truncate font-semibold">{item.title}</p>
          <p className="flex flex-wrap items-center gap-x-1.5 text-sm text-muted">
            {item.time && (
              <span className="font-medium text-fg">
                {item.day && `${dayLabel(item.day)}, `}
                {clock(item.time)}
              </span>
            )}
            {item.time && (venue || missing) && <span aria-hidden>·</span>}
            {venue && <span className="truncate">📍 {venue}</span>}
            {missing && (
              <button
                type="button"
                onClick={onChoose}
                className="inline-flex h-8 items-center font-semibold text-accent hover:underline"
              >
                {missing} →
              </button>
            )}
            {item.duration !== null && !item.end && (
              <span title="Estimated time">· ~{duration(item.duration)}</span>
            )}
            {item.cost !== null && (
              <span>
                · ~{money(groupCost(item, people)!, currency)}
                {item.costBasis === "perPerson" &&
                  ` (${money(item.cost, currency)} × ${item.quantity ?? people})`}
              </span>
            )}
          </p>
          {overlap && (
            <p className="mt-1 flex flex-wrap items-center gap-x-2 text-sm text-danger">
              <span>
                Starts {duration(overlap.minutes)} before “{overlap.after}”
                ends.
              </span>
              <button
                type="button"
                onClick={() => {
                  // Keeps the step's length when it has an end time; nothing moves until this is pressed.
                  const length = stepMinutes(item);
                  onChange({
                    time: overlap.suggest,
                    end:
                      item.end && length !== null
                        ? timeOf(minutesOf(overlap.suggest) + length)
                        : item.end,
                  });
                }}
                className="inline-flex h-8 items-center font-semibold text-accent hover:underline"
              >
                Start at {clock(overlap.suggest)}
              </button>
            </p>
          )}
        </div>
        <div className="-mr-2 -mb-2 flex w-full shrink-0 items-start justify-end sm:mr-0 sm:mb-0 sm:w-auto">
          <button
            type="button"
            aria-label={`Move ${item.title} up`}
            disabled={first}
            onClick={() => onMove(-1)}
            className={icon}
          >
            ↑
          </button>
          <button
            type="button"
            aria-label={`Move ${item.title} down`}
            disabled={last}
            onClick={() => onMove(1)}
            className={icon}
          >
            ↓
          </button>
          <button
            type="button"
            aria-label={`Edit ${item.title}`}
            aria-expanded={editing}
            onClick={() => setEditing((e) => !e)}
            className={icon}
          >
            ✎
          </button>
          <button
            type="button"
            aria-label={`Remove ${item.title}`}
            onClick={onRemove}
            className={icon}
          >
            ×
          </button>
        </div>
      </div>
      {editing && (
        <ItemEditor
          item={item}
          people={people}
          hasDate={hasDate}
          currency={currency}
          onChoose={
            item.kind === "idea" || item.kind === "custom" ? null : onChoose
          }
          onSave={(patch) => {
            onChange(patch);
            setEditing(false);
          }}
          onCancel={() => setEditing(false)}
        />
      )}
    </li>
  );
}

/** Edits one step: name, time, cost and notes. Cancel throws away only these edits. */
function ItemEditor({
  item,
  people,
  hasDate,
  currency,
  onChoose,
  onSave,
  onCancel,
}: {
  item: BuilderItem;
  people: number;
  hasDate: boolean;
  currency: string;
  onChoose: (() => void) | null;
  onSave: (patch: Partial<BuilderItem>) => void;
  onCancel: () => void;
}) {
  const [title, setTitle] = useState(item.title);
  const [time, setTime] = useState(item.time ?? "");
  const [end, setEnd] = useState(item.end ?? "");
  const [cost, setCost] = useState(item.cost === null ? "" : String(item.cost));
  const [basis, setBasis] = useState<CostBasis>(item.costBasis);
  const [quantity, setQuantity] = useState(
    item.quantity === null ? "" : String(item.quantity),
  );
  const [length, setLength] = useState(
    item.duration === null ? "" : String(item.duration),
  );
  const [notes, setNotes] = useState(item.notes);
  const costValue = cost.trim() === "" ? null : Number(cost);
  const costInvalid = costValue !== null && !(costValue >= 0);
  const quantityValue = quantity.trim() === "" ? null : Number(quantity);
  const quantityInvalid =
    quantityValue !== null &&
    !(
      Number.isInteger(quantityValue) &&
      quantityValue >= 1 &&
      quantityValue <= MaxPeople
    );
  // The usual lengths, plus the step's own when it's something else (e.g. a template's 150 min).
  const lengths = [...new Set([30, 45, 60, 90, 120, 150, 180, 240, 300, 480])];
  if (item.duration !== null && !lengths.includes(item.duration))
    lengths.push(item.duration);
  lengths.sort((a, b) => a - b);
  const field =
    "h-11 w-full rounded-lg border border-border bg-surface px-3 text-sm outline-none focus:border-accent";
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        if (costInvalid || quantityInvalid || !title.trim()) return;
        onSave({
          title: title.trim().slice(0, 120),
          time: hasDate && time ? time : null,
          end: hasDate && time && end ? end : null,
          cost: costValue,
          costBasis: basis,
          quantity: basis === "perPerson" ? quantityValue : null,
          duration: length === "" ? null : Number(length),
          notes: notes.slice(0, 1000),
        });
      }}
      className="mt-3 grid gap-3 border-t border-border pt-3 sm:grid-cols-2"
    >
      <label className="flex flex-col gap-1 text-xs text-muted sm:col-span-2">
        Name
        <input
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          maxLength={120}
          required
          className={`${field} text-fg`}
        />
      </label>
      <label className="flex flex-col gap-1 text-xs text-muted">
        Time
        <input
          type="time"
          value={time}
          disabled={!hasDate}
          onChange={(e) => setTime(e.target.value)}
          className={`${field} text-fg disabled:opacity-50`}
        />
        {!hasDate && <span>Set the plan&apos;s date first.</span>}
      </label>
      <label className="flex flex-col gap-1 text-xs text-muted">
        Ends (optional)
        <input
          type="time"
          value={end}
          disabled={!hasDate || !time}
          onChange={(e) => setEnd(e.target.value)}
          className={`${field} text-fg disabled:opacity-50`}
        />
      </label>
      <label className="flex flex-col gap-1 text-xs text-muted">
        Takes about
        <select
          value={length}
          onChange={(e) => setLength(e.target.value)}
          className={`${field} text-fg`}
        >
          <option value="">Not sure</option>
          {lengths.map((m) => (
            <option key={m} value={m}>
              {duration(m)}
            </option>
          ))}
        </select>
        {end && time && <span>The end time is used while it&apos;s set.</span>}
      </label>
      <fieldset className="flex flex-col gap-1 text-xs text-muted sm:col-span-2">
        <legend className="pb-1">Estimated cost ({currency})</legend>
        <div className="flex flex-wrap gap-2">
          <input
            inputMode="decimal"
            value={cost}
            onChange={(e) => setCost(e.target.value.replace(/[^\d.]/g, ""))}
            placeholder="Unknown"
            aria-label={`Estimated cost in ${currency}`}
            aria-invalid={costInvalid}
            className={`${field} w-32 flex-none text-fg ${costInvalid ? "border-danger" : ""}`}
          />
          <select
            value={basis}
            onChange={(e) => setBasis(e.target.value as CostBasis)}
            aria-label="Cost is"
            className={`${field} w-auto flex-none text-fg`}
          >
            <option value="group">for the group</option>
            <option value="perPerson">per person</option>
          </select>
          {basis === "perPerson" && (
            <label className="flex items-center gap-2">
              ×
              <input
                inputMode="numeric"
                value={quantity}
                onChange={(e) =>
                  setQuantity(e.target.value.replace(/[^\d]/g, ""))
                }
                placeholder={String(people)}
                aria-label="People"
                aria-invalid={quantityInvalid}
                className={`${field} w-20 text-fg ${quantityInvalid ? "border-danger" : ""}`}
              />
              people
            </label>
          )}
        </div>
        {basis === "perPerson" && costValue !== null && !costInvalid && (
          <span>
            {money(costValue * (quantityValue ?? people), currency)} for the
            group
            {quantityValue === null ? ` (${people} people in the plan)` : ""}
          </span>
        )}
      </fieldset>
      <label className="flex flex-col gap-1 text-xs text-muted sm:col-span-2">
        Notes
        <textarea
          value={notes}
          onChange={(e) => setNotes(e.target.value)}
          maxLength={1000}
          rows={2}
          className="w-full rounded-lg border border-border bg-surface px-3 py-2 text-sm text-fg outline-none focus:border-accent"
        />
      </label>
      <div className="flex flex-wrap items-center gap-2 sm:col-span-2">
        <button
          type="submit"
          className="h-11 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg"
        >
          Done
        </button>
        <button
          type="button"
          onClick={onCancel}
          className="h-11 rounded-lg border border-border px-4 text-sm"
        >
          Cancel
        </button>
        {onChoose && (
          <button
            type="button"
            onClick={onChoose}
            className="h-11 rounded-lg px-3 text-sm font-semibold text-accent hover:underline"
          >
            {item.place || item.refId ? "Change" : "Choose"}{" "}
            {item.kind === "movie" ? "movie" : "place"}
          </button>
        )}
      </div>
    </form>
  );
}

function PlanSummary({
  draft,
  summary,
  currency,
  signedIn,
  saving,
  error,
  onSave,
  onChoose,
  onReset,
  editing,
  dirty,
  conflict,
  onOverwrite,
  onReload,
  onDiscard,
}: {
  editing: boolean;
  dirty: boolean;
  conflict: boolean;
  onOverwrite: () => void;
  onReload: () => void;
  onDiscard: () => void;
  draft: BuilderDraft;
  summary: ReturnType<typeof summarize>;
  currency: string;
  signedIn: boolean;
  saving: boolean;
  error: { text: string; field?: string } | null;
  onSave: (schedule: boolean) => void;
  onChoose: (key: string) => void;
  onReset: () => void;
}) {
  return (
    <div className="space-y-4 rounded-2xl border border-border bg-surface p-4 sm:p-5">
      <h2 className="text-lg font-semibold">Plan summary</h2>
      <SummaryFacts draft={draft} summary={summary} currency={currency} />
      {summary.missing.length > 0 && (
        <div className="space-y-1 rounded-lg bg-accent/10 p-3">
          <p className="text-xs font-semibold text-accent">Still to choose</p>
          <ul className="space-y-0.5">
            {summary.missing.map((m) => (
              <li key={m.key}>
                <button
                  type="button"
                  onClick={() => onChoose(m.key)}
                  className="text-left text-sm hover:text-accent hover:underline"
                >
                  {m.text}
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}
      {error && !conflict && (
        <p role="alert" className="text-sm text-danger">
          {error.text}
        </p>
      )}
      {conflict && (
        <div
          role="alert"
          className="space-y-2 rounded-lg border border-danger/40 bg-danger/10 p-3 text-sm"
        >
          <p className="font-semibold">
            This plan was changed somewhere else since you opened it.
          </p>
          <p className="text-muted">
            Your edits are still here. Load the latest version (your edits are
            dropped), or save yours over it.
          </p>
          <div className="flex flex-wrap gap-2">
            <button
              type="button"
              onClick={onReload}
              className="h-11 rounded-lg border border-border px-3 font-semibold hover:border-accent"
            >
              Load latest
            </button>
            <button
              type="button"
              disabled={saving}
              onClick={onOverwrite}
              className="h-11 rounded-lg bg-accent px-3 font-semibold text-accent-fg disabled:opacity-60"
            >
              Save mine over it
            </button>
          </div>
        </div>
      )}
      <div className="space-y-2">
        {editing ? (
          <>
            <button
              type="button"
              disabled={saving || (!dirty && draft.status !== "draft")}
              onClick={() => onSave(false)}
              className="h-12 w-full rounded-xl bg-accent text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60"
            >
              {saving ? "Saving…" : dirty ? "Save changes" : "No changes yet"}
            </button>
            {draft.status === "draft" && (
              <button
                type="button"
                disabled={saving}
                onClick={() => onSave(true)}
                className="h-12 w-full rounded-xl border border-border text-sm font-semibold hover:border-accent disabled:opacity-60"
              >
                Save & schedule
              </button>
            )}
            {dirty && (
              <button
                type="button"
                onClick={onDiscard}
                className="w-full text-center text-xs text-muted hover:text-danger"
              >
                Discard changes
              </button>
            )}
            {/* The export is the saved plan (its UTC times come from the server), so only once nothing is unsaved. */}
            {draft.planId && !dirty && (
              <AddToCalendar
                href={`/plans/${draft.planId}/calendar`}
                hasDate={!!draft.date}
              />
            )}
          </>
        ) : (
          <>
            <button
              type="button"
              disabled={saving}
              onClick={() => onSave(true)}
              className="h-12 w-full rounded-xl bg-accent text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60"
            >
              {saving ? "Saving…" : "Save & schedule"}
            </button>
            <button
              type="button"
              disabled={saving}
              onClick={() => onSave(false)}
              className="h-12 w-full rounded-xl border border-border text-sm font-semibold hover:border-accent disabled:opacity-60"
            >
              Save draft
            </button>
            <p className="text-center text-xs text-muted">
              {signedIn
                ? "Saving adds it to My plans. Venues can be chosen later."
                : "Free. We'll ask you to sign in or create an account when you save; this draft stays on this device."}
            </p>
            <button
              type="button"
              onClick={onReset}
              className="w-full text-center text-xs text-muted hover:text-danger"
            >
              Start over
            </button>
          </>
        )}
      </div>
    </div>
  );
}
