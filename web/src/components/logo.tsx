import { useId } from "react";

/**
 * Scoutzo's mark: a scout's lens (searching) with a play triangle inside (watching).
 * Drawn in the theme's accent gradient (tokens), so it follows the theme. The same shape is the favicon (src/app/icon.svg).
 */
export function LogoMark({ className = "size-7" }: { className?: string }) {
  const id = useId();
  const paint = `url(#${id})`;
  return (
    <svg viewBox="0 0 32 32" fill="none" aria-hidden className={className}>
      <defs>
        <linearGradient id={id} x1="2" y1="2" x2="30" y2="30" gradientUnits="userSpaceOnUse">
          <stop offset="0" style={{ stopColor: "var(--accent)" }} />
          <stop offset="0.6" style={{ stopColor: "var(--accent-2)" }} />
          <stop offset="1" style={{ stopColor: "var(--accent-3)" }} />
        </linearGradient>
      </defs>
      <circle cx="14" cy="14" r="9.5" stroke={paint} strokeWidth="3.5" />
      <path d="M21.2 21.2 27.5 27.5" stroke={paint} strokeWidth="4" strokeLinecap="round" />
      <path d="M11.6 9.6 18.8 14l-7.2 4.4Z" fill={paint} strokeLinejoin="round" stroke={paint} strokeWidth="1" />
    </svg>
  );
}
