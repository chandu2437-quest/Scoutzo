import Form from "next/form";
import Link from "next/link";
import { ComingSoon } from "@/components/coming-soon";
import { languages } from "@/lib/languages";

export default function HomePage() {
  return (
    <div className="space-y-10">
      <section className="rounded-2xl border border-border bg-surface px-6 py-10 sm:px-10 sm:py-14">
        <h1 className="max-w-2xl text-balance text-3xl font-semibold tracking-tight sm:text-4xl">
          What to watch, and where it&apos;s streaming in your country.
        </h1>
        <p className="mt-3 max-w-xl text-muted">
          Movies and series in English, Telugu, Hindi, Tamil, Malayalam and Korean.
        </p>
        <Form action="/browse" className="mt-6 flex max-w-xl gap-2">
          <input
            name="q"
            type="search"
            placeholder="Search titles…"
            aria-label="Search titles"
            className="h-11 flex-1 rounded-lg border border-border bg-bg px-4 text-sm outline-none placeholder:text-muted focus:border-accent"
          />
          <button type="submit" className="h-11 rounded-lg bg-accent px-5 text-sm font-semibold text-accent-fg hover:opacity-90">
            Search
          </button>
        </Form>
        <div className="mt-5 flex flex-wrap gap-2">
          {Object.entries(languages).map(([code, name]) => (
            <Link
              key={code}
              href={`/browse?language=${code}`}
              className="rounded-full border border-border px-3 py-1 text-xs text-muted hover:border-accent hover:text-fg"
            >
              {name}
            </Link>
          ))}
        </div>
      </section>

      <div className="grid gap-4 sm:grid-cols-3">
        <ComingSoon title="Trending near you">The personalised home feed arrives with the Discovery module.</ComingSoon>
        <ComingSoon title="New on your services">Needs your streaming services (Users) and availability data.</ComingSoon>
        <Link href="/new-and-leaving?type=leaving" className="group rounded-xl border border-border bg-surface p-5 hover:border-accent">
          <h2 className="text-sm font-semibold group-hover:text-accent">Leaving soon →</h2>
          <p className="mt-1 text-sm text-muted">Titles about to leave services in your country, with confirmed and estimated dates labelled.</p>
        </Link>
      </div>
    </div>
  );
}
