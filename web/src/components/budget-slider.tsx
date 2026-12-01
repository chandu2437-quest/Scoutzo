"use client";

import { useId, useState } from "react";
import { budgetFromInput, formatMoney, otherBudget, shownBudget, sliderPosition, type BudgetBasis, type TripLimits } from "@/lib/trips";

/**
 * The trip budget (spec V3 §4): a slider with an editable amount, for the whole group or per person. One group total
 * is kept underneath, so switching between the two never changes the money. The label follows the thumb while
 * dragging; the search is asked for (`onCommit`) only on release, on an arrow-key step, or when a typed amount is
 * confirmed. A typed amount may lie outside the slider's range (the thumb then sits at the end).
 */
export function BudgetSlider({
  total,
  basis,
  people,
  limits,
  onCommit,
  onBasis,
}: {
  total: number;
  basis: BudgetBasis;
  people: number;
  limits: TripLimits;
  onCommit: (total: number) => void;
  onBasis: (basis: BudgetBasis) => void;
}) {
  const id = useId();
  // While dragging or typing, the amount shown runs ahead of the committed total.
  const [dragging, setDragging] = useState<number | null>(null);
  const [text, setText] = useState<string | null>(null);
  const live = dragging ?? total;
  const view = { budget: live, basis, people };
  const shown = shownBudget(view);
  const typed = text === null ? null : budgetFromInput(text, basis, people);
  const invalid = text !== null && text.trim() !== "" && typed === null;

  const commitText = () => {
    if (typed !== null && typed !== total) onCommit(typed);
    setText(null);
  };
  const commitDrag = () => {
    if (dragging !== null && dragging !== total) onCommit(dragging);
    setDragging(null);
  };

  const other = `${formatMoney(otherBudget(view), limits.currency)} ${basis === "group" ? "per person" : "for the group"}`;
  const overMax = live > limits.budgetMax;

  return (
    <fieldset className="min-w-0 space-y-2">
      <legend className="sr-only">Budget</legend>
      <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
        <div role="radiogroup" aria-label="Budget is for" className="inline-flex rounded-lg border border-border p-0.5">
          {(["group", "perPerson"] as const).map((b) => (
            <button
              key={b}
              type="button"
              role="radio"
              aria-checked={basis === b}
              onClick={() => onBasis(b)}
              className={`h-10 rounded-md px-3 text-sm font-medium ${basis === b ? "bg-accent text-accent-fg" : "text-muted hover:text-fg"}`}
            >
              {b === "group" ? "Group budget" : "Per person"}
            </button>
          ))}
        </div>
        <label htmlFor={`${id}-amount`} className="sr-only">
          {basis === "group" ? "Group budget" : "Budget per person"} in {limits.currency}
        </label>
        <input
          id={`${id}-amount`}
          inputMode="decimal"
          autoComplete="off"
          aria-invalid={invalid}
          aria-describedby={`${id}-other`}
          value={text ?? formatMoney(shown, limits.currency)}
          // The formatted amount is itself a valid entry, so focusing only selects it: typing replaces it.
          onFocus={(e) => e.target.select()}
          onChange={(e) => setText(e.target.value)}
          onBlur={commitText}
          onKeyDown={(e) => {
            if (e.key === "Enter") {
              commitText();
              e.currentTarget.blur();
            } else if (e.key === "Escape") {
              setText(null);
              e.currentTarget.blur();
            }
          }}
          className={`h-11 w-32 rounded-lg border bg-bg px-3 text-base font-semibold tabular-nums ${invalid ? "border-danger" : "border-border focus:border-accent"}`}
        />
        <span id={`${id}-other`} className="text-sm text-muted" aria-live="polite">
          {invalid ? "Enter an amount, such as 1500." : other}
        </span>
      </div>
      <div className="flex items-center gap-3">
        <span aria-hidden className="shrink-0 text-xs text-muted tabular-nums">
          {formatMoney(limits.budgetMin, limits.currency)}
        </span>
        <input
          type="range"
          aria-label="Group budget"
          aria-valuetext={`${formatMoney(live, limits.currency)} for the group, ${formatMoney(live / people, limits.currency)} per person`}
          min={limits.budgetMin}
          max={limits.budgetMax}
          step={limits.budgetStep}
          value={sliderPosition(live, limits)}
          onChange={(e) => setDragging(Number(e.target.value))}
          onPointerUp={commitDrag}
          onKeyUp={commitDrag}
          onBlur={commitDrag}
          className="h-11 min-w-0 flex-1 cursor-pointer accent-[var(--accent)]"
        />
        <span aria-hidden className="shrink-0 text-xs text-muted tabular-nums">
          {formatMoney(limits.budgetMax, limits.currency)}
          {overMax ? "+" : ""}
        </span>
      </div>
    </fieldset>
  );
}
