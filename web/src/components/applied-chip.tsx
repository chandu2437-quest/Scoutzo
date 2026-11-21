import Link from "next/link";

const style =
  "inline-flex h-9 shrink-0 items-center gap-1 rounded-full bg-accent pl-3 pr-1.5 text-[13px] font-medium whitespace-nowrap text-accent-fg transition hover:opacity-90";

/** The × inside a selected chip: shows that tapping it again removes it. */
export function RemoveMark() {
  return (
    <span aria-hidden className="ml-0.5 grid size-5 place-items-center rounded-full bg-black/15 text-xs leading-none">
      ×
    </span>
  );
}

/** A filter that's on, shown where it's always visible, with × to remove it (a link: the state lives in the URL). */
export function AppliedLink({ href, label }: { href: string; label: string }) {
  return (
    <Link href={href} scroll={false} aria-label={`Remove ${label}`} className={style}>
      {label}
      <RemoveMark />
    </Link>
  );
}

/** The same for filters held in the page (a button). */
export function AppliedButton({ onRemove, label }: { onRemove: () => void; label: string }) {
  return (
    <button type="button" onClick={onRemove} aria-label={`Remove ${label}`} className={style}>
      {label}
      <RemoveMark />
    </button>
  );
}
