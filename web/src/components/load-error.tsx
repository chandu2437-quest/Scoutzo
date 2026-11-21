"use client";

/** A section that couldn't load: says so plainly and offers Retry (other sections keep working). */
export function LoadError({
  message = "This couldn't be loaded right now.",
  onRetry,
}: {
  message?: string;
  onRetry?: () => void;
}) {
  return (
    <div
      role="status"
      className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-border bg-surface p-4 text-sm text-muted"
    >
      <span>{message}</span>
      {onRetry && (
        <button
          type="button"
          onClick={onRetry}
          className="inline-flex h-9 items-center rounded-lg border border-border px-3 font-medium text-fg hover:border-accent hover:text-accent"
        >
          Retry
        </button>
      )}
    </div>
  );
}
