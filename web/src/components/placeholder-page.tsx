import Link from "next/link";

/** A page that exists in the navigation but whose feature is not built yet. Shows no invented data. */
export function PlaceholderPage({ title, description, items }: { title: string; description: string; items: string[] }) {
  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
        <p className="mt-1 text-sm text-muted">{description}</p>
      </div>
      <section className="rounded-xl border border-dashed border-border bg-surface/60 p-6">
        <p className="text-xs font-semibold uppercase tracking-wider text-accent">Coming soon</p>
        <p className="mt-2 text-sm text-muted">This page is a placeholder. It will include:</p>
        <ul className="mt-3 list-disc space-y-1 pl-5 text-sm">
          {items.map((item) => (
            <li key={item}>{item}</li>
          ))}
        </ul>
      </section>
      <Link href="/" className="inline-block text-sm text-muted hover:text-accent">
        ← Back to home
      </Link>
    </div>
  );
}
