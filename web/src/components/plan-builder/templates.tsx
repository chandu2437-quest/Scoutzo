"use client";

import { useEffect, useRef, useState } from "react";
import { builderTemplates } from "@/app/actions/plan-builder";
import { builtInTemplates, type PlanTemplate } from "@/lib/plan-templates";

/** The editorial templates at once, then the multi-step ideas once they arrive (they come from the API). */
function useTemplates(): PlanTemplate[] {
  const [ideas, setIdeas] = useState<PlanTemplate[]>([]);
  useEffect(() => {
    let live = true;
    builderTemplates()
      .then((t) => live && setIdeas(t))
      .catch(() => {
        /* Ideas are extra; the editorial templates still work. */
      });
    return () => {
      live = false;
    };
  }, []);
  return [...builtInTemplates, ...ideas];
}

function TemplateCard({
  template,
  onPick,
}: {
  template: PlanTemplate;
  onPick: () => void;
}) {
  return (
    <button
      type="button"
      onClick={onPick}
      className="flex min-h-14 w-full min-w-0 items-center gap-3 rounded-xl border border-border bg-bg px-3 py-2 text-left hover:border-accent"
    >
      <span aria-hidden className="text-xl">
        {template.icon}
      </span>
      <span className="min-w-0 flex-1">
        <span className="block truncate text-sm font-semibold">
          {template.title}
        </span>
        <span className="block truncate text-xs text-muted">
          {template.note}
        </span>
      </span>
    </button>
  );
}

/** Empty itinerary: the three editorial templates, and "More templates" for the ideas. */
export function TemplateStarter({
  onPick,
}: {
  onPick: (template: PlanTemplate) => void;
}) {
  const [more, setMore] = useState(false);
  return (
    <div className="space-y-2 text-left">
      <p className="text-center text-xs text-muted">Or start from a template</p>
      <div className="grid grid-cols-1 gap-2 sm:grid-cols-3">
        {builtInTemplates.map((t) => (
          <TemplateCard key={t.id} template={t} onPick={() => onPick(t)} />
        ))}
      </div>
      <div className="text-center">
        <button
          type="button"
          onClick={() => setMore(true)}
          className="h-9 text-[13px] font-semibold text-accent hover:underline"
        >
          More templates
        </button>
      </div>
      {more && (
        <TemplateDialog
          stepCount={0}
          onApply={(t) => {
            setMore(false);
            onPick(t);
          }}
          onClose={() => setMore(false)}
        />
      )}
    </div>
  );
}

/**
 * Choose a template. With steps already in the plan, asks whether to add after them (default) or replace them; Cancel or
 * Escape leaves the itinerary unchanged.
 */
export function TemplateDialog({
  stepCount,
  onApply,
  onClose,
}: {
  stepCount: number;
  onApply: (template: PlanTemplate, mode: "append" | "replace") => void;
  onClose: () => void;
}) {
  const templates = useTemplates();
  const [chosen, setChosen] = useState<PlanTemplate | null>(null);
  const panel = useRef<HTMLDivElement>(null);
  const addButton = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    const opener = document.activeElement as HTMLElement | null;
    panel.current?.focus();
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && onClose();
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("keydown", onKey);
      opener?.focus?.();
    };
  }, [onClose]);
  useEffect(() => {
    if (chosen) addButton.current?.focus();
  }, [chosen]);

  const pick = (t: PlanTemplate) =>
    stepCount === 0 ? onApply(t, "append") : setChosen(t);

  return (
    <div
      className="fixed inset-0 z-50 flex items-end justify-center bg-black/40 sm:items-center sm:p-4"
      onClick={onClose}
    >
      <div
        ref={panel}
        tabIndex={-1}
        role="dialog"
        aria-modal="true"
        aria-labelledby="template-heading"
        onClick={(e) => e.stopPropagation()}
        className="flex max-h-[85vh] w-full max-w-lg flex-col rounded-t-2xl border border-border bg-bg shadow-2xl outline-none sm:rounded-2xl"
        style={{ paddingBottom: "env(safe-area-inset-bottom)" }}
      >
        <div className="flex h-14 shrink-0 items-center justify-between gap-3 border-b border-border px-4">
          <h2
            id="template-heading"
            className="truncate text-base font-semibold"
          >
            {chosen ? `Use “${chosen.title}”?` : "Start from a template"}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="grid size-11 place-items-center rounded-full text-lg text-muted hover:bg-surface"
          >
            ×
          </button>
        </div>
        {chosen ? (
          <div className="space-y-4 p-4">
            <p className="text-sm">
              {chosen.steps.length} steps to fill in:{" "}
              <span className="font-medium">{chosen.note}</span>. Your plan
              already has {stepCount} {stepCount === 1 ? "step" : "steps"}.
            </p>
            <div className="flex flex-col gap-2 sm:flex-row-reverse">
              <button
                ref={addButton}
                type="button"
                onClick={() => onApply(chosen, "append")}
                className="h-11 rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg"
              >
                Add after your steps
              </button>
              <button
                type="button"
                onClick={() => onApply(chosen, "replace")}
                className="h-11 rounded-xl border border-border px-4 text-sm font-semibold hover:border-danger hover:text-danger"
              >
                Replace your {stepCount === 1 ? "step" : `${stepCount} steps`}
              </button>
              <button
                type="button"
                onClick={onClose}
                className="h-11 rounded-xl px-4 text-sm text-muted hover:text-fg sm:mr-auto"
              >
                Cancel
              </button>
            </div>
          </div>
        ) : (
          <div className="min-h-0 space-y-2 overflow-y-auto p-4">
            <p className="text-xs text-muted">
              Each step is a placeholder: choose the place or movie when you’re
              ready. Times are suggestions you can change.
            </p>
            {templates.map((t) => (
              <TemplateCard key={t.id} template={t} onPick={() => pick(t)} />
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
