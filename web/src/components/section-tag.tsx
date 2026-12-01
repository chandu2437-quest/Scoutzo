/** One or two words highlighted beside a section title ("For you", "Top rated"); the longer why is its tooltip. */
export function SectionTag({ children, hint }: { children: React.ReactNode; hint?: string }) {
  return (
    <span
      title={hint}
      className="shrink-0 whitespace-nowrap rounded-full bg-linear-to-r from-accent/15 to-accent-2/15 px-2 py-0.5 text-[11px] font-semibold tracking-wide text-accent uppercase ring-1 ring-accent/15"
    >
      {children}
    </span>
  );
}
