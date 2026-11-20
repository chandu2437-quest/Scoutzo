/** Placeholder for a feature whose backend module has not been built yet. Never shows invented data. */
export function ComingSoon({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="rounded-xl border border-dashed border-border bg-surface/60 p-5">
      <h2 className="text-sm font-semibold text-fg">{title}</h2>
      <p className="mt-1 text-sm text-muted">{children}</p>
    </section>
  );
}
