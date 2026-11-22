/**
 * Downloads the plan as a calendar file (.ics) built by the API from the plan's UTC instants: one event per timed step,
 * ending at its end time or estimated duration (never a made-up length), or one event for a dated plan without times.
 * `href` is `/plans/{id}/calendar` (the owner's, with notes) or `/p/{token}/calendar` (a shared link, without notes).
 * Hidden until the plan has a date.
 */
export function AddToCalendar({
  href,
  hasDate,
  compact = false,
}: {
  href: string;
  hasDate: boolean;
  compact?: boolean;
}) {
  if (!hasDate) {
    return compact ? null : (
      <p className="text-xs text-muted">
        Pick a date to add the plan to your calendar.
      </p>
    );
  }
  return (
    <a
      href={href}
      download
      className={
        compact
          ? "inline-flex h-8 items-center gap-1.5 rounded-lg border border-border bg-bg/70 px-3 text-[13px] font-semibold hover:border-accent"
          : "inline-flex h-10 w-full items-center justify-center gap-1.5 rounded-lg border border-border bg-bg px-4 text-sm font-medium hover:border-accent"
      }
    >
      {compact ? "📅 Add to calendar" : "📅 Add to calendar (.ics)"}
    </a>
  );
}
