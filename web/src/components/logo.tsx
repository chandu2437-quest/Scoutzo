/**
 * Quest's mark: a lens whose handle doubles as the tail of a "Q" (searching), with a play triangle inside (watching).
 * Drawn in currentColor so it follows the theme. The same shape is the favicon (src/app/icon.svg).
 */
export function LogoMark({ className = "size-7" }: { className?: string }) {
  return (
    <svg viewBox="0 0 32 32" fill="none" aria-hidden className={className}>
      <circle cx="14" cy="14" r="9.5" stroke="currentColor" strokeWidth="3.5" />
      <path d="M21.2 21.2 27.5 27.5" stroke="currentColor" strokeWidth="4" strokeLinecap="round" />
      <path d="M11.6 9.6 18.8 14l-7.2 4.4Z" fill="currentColor" strokeLinejoin="round" stroke="currentColor" strokeWidth="1" />
    </svg>
  );
}
