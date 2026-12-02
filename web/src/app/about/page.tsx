import type { Metadata } from "next";
import Link from "next/link";
import { LogoMark } from "@/components/logo";

export const metadata: Metadata = {
  title: "About",
  description: "Scoutzo helps you discover your next favourite story and where it's streaming in your country.",
};

const available = [
  {
    title: "Discover movies and series",
    body: "Browse a growing catalogue by genre, language, type and year, or search by title. Each title has its story, rating, runtime and genres.",
  },
  {
    title: "Made for many languages",
    body: "English, Telugu, Hindi, Tamil, Malayalam and Korean titles side by side, with original titles shown in their own script.",
  },
  {
    title: "What's new",
    body: "The home page highlights recent releases from the last 90 days, plus popular titles in every genre.",
  },
];

const comingSoon = [
  {
    title: "Where to watch, in your country",
    body: "Which streaming services carry a title in the US or India, and whether it's included in a subscription, free with ads, or to rent or buy. What's available in India isn't always available in the US, so Scoutzo keeps the two apart.",
  },
  {
    title: "Arriving and leaving",
    body: "When a title arrived on a service and, where reliable data exists, when it leaves. A confirmed leaving date is always labelled differently from an estimate.",
  },
  {
    title: "Release calendars",
    body: "Upcoming theatrical and streaming releases for each country.",
  },
  {
    title: "Watchlist and alerts",
    body: "Save titles and get told when they become available, are about to leave, or are released.",
  },
  {
    title: "Smarter search",
    body: "Describe what you're in the mood for, such as “a Telugu suspense thriller from the last few years, rated 7+, no horror”, and get matching titles you can actually watch.",
  },
];

export default function AboutPage() {
  return (
    <article className="mx-auto max-w-3xl space-y-8">
      <header className="space-y-4">
        <LogoMark className="size-12 text-accent" />
        <h1 className="text-balance text-3xl font-semibold tracking-tight sm:text-4xl">About Scoutzo</h1>
        <p className="text-lg text-muted">
          Scoutzo helps you discover your next favourite story, and shows where you can watch it in your country. It brings movies and
          series from many languages into one place, so you spend less time searching across apps and more time watching.
        </p>
      </header>

      <Section title="What you can do today">
        <FeatureList items={available} />
        <Link href="/browse" className="inline-block rounded-lg bg-accent px-5 py-2.5 text-sm font-semibold text-accent-fg hover:opacity-90">
          Start browsing
        </Link>
      </Section>

      <Section title="Coming soon">
        <FeatureList items={comingSoon} muted />
      </Section>

      <Section title="Information you can trust">
        <ul className="list-disc space-y-2 pl-5 text-fg/90">
          <li>Streaming availability and release dates come only from licensed data providers. Scoutzo never guesses them.</li>
          <li>Every availability record shows its source and when it was last checked.</li>
          <li>Dates a provider published are kept apart from dates Scoutzo first noticed, and confirmed leaving dates from estimates.</li>
          <li>Where Scoutzo has no verified information, it says so instead of showing something that might be wrong.</li>
        </ul>
      </Section>

      <Section title="What Scoutzo counts">
        <p className="text-fg/90">
          To see which features are useful, Scoutzo counts how often a few things happen: a plan is saved, scheduled or shared, a trip is
          searched, and a link to another site is opened (only the kind of site, such as a map or a hotel search). These are plain counts.
          They never include who you are, your account, what you searched for, the address you opened or where you are.
        </p>
      </Section>

      <Section title="Where we are">
        <p className="text-fg/90">
          Scoutzo is starting in the <strong>United States</strong> and <strong>India</strong>, with more countries to follow.
          This is an early preview: features are being added step by step, and your feedback shapes what comes next.
        </p>
      </Section>

      <Section title="Credits">
        <p className="text-sm text-muted">
          Title information and images are provided by{" "}
          <a href="https://www.themoviedb.org/" target="_blank" rel="noopener noreferrer" className="text-fg underline hover:text-accent">
            TMDB
          </a>
          . This product uses the TMDB API but is not endorsed or certified by TMDB.
        </p>
      </Section>
    </article>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="space-y-5">
      <h2 className="text-xl font-semibold tracking-tight">{title}</h2>
      {children}
    </section>
  );
}

function FeatureList({ items, muted }: { items: { title: string; body: string }[]; muted?: boolean }) {
  return (
    <ul className="grid gap-4 sm:grid-cols-2">
      {items.map((item) => (
        <li
          key={item.title}
          className={`rounded-xl border p-5 ${muted ? "border-dashed border-border bg-surface/50" : "border-border bg-surface"}`}
        >
          <h3 className="font-medium">{item.title}</h3>
          <p className="mt-1.5 text-sm text-muted">{item.body}</p>
        </li>
      ))}
    </ul>
  );
}
