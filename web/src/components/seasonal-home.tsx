import Link from "next/link";
import { connection } from "next/server";
import { getFeatures, getSeason, type Season } from "@/lib/api/context";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";
import { localDate } from "@/lib/plan-link";

/** Home's category shortcuts (spec V3 §2). Events appear only once an events provider covers the country (none yet). */
const categories = [
  { href: "/movies", label: "Movies", icon: "🎬" },
  { href: "/restaurants", label: "Dining", icon: "🍽️" },
  { href: "/activities", label: "Activities", icon: "🎳" },
  { href: "/discover/vacation", label: "Trips", icon: "🧳" },
];

const vacation = "/discover/vacation";

const occasionActions: Record<string, { label: string; href: string }> = {
  vacation: { label: "Plan a getaway", href: "/discover/vacation" },
  weekend: { label: "Weekend ideas", href: "/discover/weekend" },
  "date-night": { label: "Date night", href: "/discover/date-night" },
  tonight: { label: "Tonight", href: "/discover/tonight" },
};

function day(date: string): string {
  return new Date(`${date}T12:00:00Z`).toLocaleDateString("en-US", { weekday: "short", day: "numeric", month: "short", timeZone: "UTC" });
}

/**
 * The seasonal top of Home (flag V3.SeasonalHome): category shortcuts, then the holiday campaign whose window includes
 * today in the viewer's zone (a long weekend promotes trips), and the next holidays. Every date names its source; with no
 * holiday near, only the shortcuts show and the evergreen sections below carry the page.
 */
export async function SeasonalHome() {
  await connection();
  const features = await getFeatures();
  if (!features.seasonalHome) return null;
  const location = await getViewerLocation();
  const time = await getViewerTime(location.country);
  const season = await getSeason(location.country, location.region, time.timeZone, localDate(time.timeZone));

  return (
    <div className="flex flex-col gap-3">
      <nav aria-label="Categories" className="-mx-4 flex gap-2 overflow-x-auto px-4 [scrollbar-width:none] sm:mx-0 sm:grid sm:grid-cols-4 sm:px-0">
        {categories.map((c) => (
          <Link
            key={c.href}
            href={features.trips && c.href === vacation ? "/trips" : c.href}
            className="inline-flex h-11 shrink-0 items-center justify-center gap-2 rounded-full border border-border bg-surface px-4 text-sm font-medium hover:border-accent hover:text-accent sm:rounded-xl"
          >
            <span aria-hidden>{c.icon}</span>
            {c.label}
          </Link>
        ))}
      </nav>
      {season && <SeasonBanner season={season} trips={features.trips} />}
    </div>
  );
}

function SeasonBanner({ season, trips }: { season: Season; trips: boolean }) {
  const campaign = season.campaign;
  const next = season.upcoming.filter((h) => h.date !== campaign?.holiday.date).slice(0, 3);
  if (!campaign && next.length === 0) return null;
  return (
    <section aria-labelledby="season" className="flex flex-col gap-2 rounded-2xl border border-accent/25 bg-accent/5 p-4 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0">
        {campaign ? (
          <>
            <h2 id="season" className="text-lg font-semibold tracking-tight">
              {campaign.title}
            </h2>
            <p className="text-sm text-muted">{campaign.subtitle}</p>
          </>
        ) : (
          <h2 id="season" className="text-sm font-medium">
            Coming up
          </h2>
        )}
        {next.length > 0 && (
          <ul aria-label="Upcoming holidays" className="mt-1 flex flex-wrap gap-x-3 gap-y-1 text-xs text-muted">
            {next.map((h) => (
              <li key={`${h.date}-${h.name}`}>
                {h.name} · {day(h.date)}
              </li>
            ))}
          </ul>
        )}
        <p className="mt-1 text-[11px] text-muted">
          Dates: {[...new Set([campaign?.holiday.source, ...next.map((h) => h.source)].filter(Boolean))].join(", ")}
          {season.notes.length > 0 ? `. ${season.notes.join(" ")}` : ""}
        </p>
      </div>
      {campaign && (
        <div className="flex flex-wrap gap-2">
          {campaign.occasions
            .map((o) => occasionActions[o])
            .filter(Boolean)
            .map((a, i) => (
              <Link
                key={a.href}
                href={trips && a.href === vacation ? "/trips" : a.href}
                className={`inline-flex h-11 items-center rounded-lg px-4 text-sm font-medium ${i === 0 ? "bg-accent text-accent-fg" : "border border-border bg-surface hover:border-accent hover:text-accent"}`}
              >
                {a.label}
              </Link>
            ))}
        </div>
      )}
    </section>
  );
}
