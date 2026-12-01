import Image from "next/image";
import type { AccessType, ItemAvailability, Offer } from "@/lib/api/availability";
import type { Market } from "@/lib/api/reference";
import { formatDate, formatPrice } from "@/lib/format";
import { CountryPicker } from "./country-picker";
import { isTmdbPath, tmdbSrc } from "./poster";
import { ExternalIcon } from "@/components/icons";

/** Sections in TMDB/JustWatch's order: what most people look for first. */
const groups: { key: string; label: string; verb: string; accessTypes: AccessType[] }[] = [
  { key: "stream", label: "Stream", verb: "stream", accessTypes: ["subscription"] },
  { key: "free", label: "Free", verb: "watch free", accessTypes: ["free"] },
  { key: "ads", label: "With ads", verb: "watch with ads", accessTypes: ["ads"] },
  { key: "rent", label: "Rent", verb: "rent", accessTypes: ["rent"] },
  { key: "buy", label: "Buy", verb: "buy", accessTypes: ["buy"] },
];

const qualityLabel = { sd: "SD", hd: "HD", uhd: "4K" } as const;

type Props = {
  availability: ItemAvailability;
  market: Market;
  markets: Market[];
  hrefFor: (country: string) => string;
};

/**
 * Where to watch, laid out like TMDB's watch page: a one-line summary ("Available to stream on Netflix…"), then one row of
 * provider icons per way to watch (Stream / Free / With ads / Rent / Buy), and the JustWatch credit with a link to every
 * service's offer. Each icon names its provider (tooltip and caption) and links to the per-country page from the feed.
 */
export function WhereToWatch({ availability, market, markets, hrefFor }: Props) {
  const offers = availability.offers;
  const lastVerified = offers.map((o) => o.lastVerifiedAt).sort().at(-1);
  const sources = [...new Set(offers.map((o) => o.source))];
  const justWatch = sources.includes("tmdb-justwatch");
  const link = offers.find((o) => o.deepLink)?.deepLink;
  const sections = groups
    .map((g) => ({ ...g, offers: dedupe(offers.filter((o) => g.accessTypes.includes(o.accessType))) }))
    .filter((g) => g.offers.length > 0);

  return (
    <section aria-labelledby="where-to-watch" className="rounded-xl border border-border bg-surface p-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 id="where-to-watch" className="font-semibold">
          Where to watch in {market.name}
        </h2>
        <CountryPicker markets={markets} current={market.country} hrefFor={hrefFor} />
      </div>

      {sections.length === 0 ? (
        <p className="mt-4 text-sm text-muted">Not on any streaming service in {market.name} yet, as far as our streaming data shows.</p>
      ) : (
        <>
          {/* Summary banner, like "Available to Rent or Buy" on TMDB. */}
          <p className="mt-3 rounded-lg bg-accent/10 px-3 py-2 text-sm">
            <span className="font-semibold">{summary(sections)}</span>
          </p>
          <div className="mt-4 space-y-4">
            {sections.map((g) => (
              <div key={g.key} className="flex gap-4">
                <h3 className="w-16 shrink-0 pt-3 text-xs font-semibold uppercase tracking-wider text-muted">{g.label}</h3>
                <ul className="flex min-w-0 flex-1 flex-wrap gap-3">
                  {g.offers.map((o) => (
                    <ProviderIcon key={`${o.providerId}-${o.accessType}`} offer={o} verb={g.verb} />
                  ))}
                </ul>
              </div>
            ))}
          </div>
        </>
      )}

      {lastVerified && (
        <div className="mt-5 flex flex-wrap items-center justify-between gap-3 border-t border-border pt-4 text-xs text-muted">
          <p className="min-w-0 flex-1">
            {/* JustWatch's terms: their data must be credited. */}
            {justWatch ? (
              <>
                Streaming data powered by{" "}
                <a href="https://www.justwatch.com" target="_blank" rel="noopener noreferrer" className="font-semibold text-fg underline hover:text-accent">
                  JustWatch
                </a>{" "}
                via TMDB
              </>
            ) : (
              <>Source: {sources.join(", ")}</>
            )}{" "}
            · checked {formatDate(lastVerified.slice(0, 10))}. Prices and picture quality vary by service; check before you pay.
          </p>
          {link && (
            <a
              href={link}
              target="_blank"
              rel="noopener noreferrer"
              className="shrink-0 rounded-lg border border-border px-3 py-1.5 font-medium text-fg hover:border-accent hover:text-accent"
            >
              Prices &amp; all options <ExternalIcon />
            </a>
          )}
        </div>
      )}
    </section>
  );
}

/** One provider: its logo as the icon, its name under it, and price/quality or "since" when the source gives them. */
function ProviderIcon({ offer, verb }: { offer: Offer; verb: string }) {
  const since = offer.availableFrom ? `since ${formatDate(offer.availableFrom)}` : null;
  const extra = [
    offer.price != null && offer.currency ? formatPrice(offer.price, offer.currency) : null,
    offer.quality ? qualityLabel[offer.quality] : null,
  ]
    .filter(Boolean)
    .join(" ");
  const title = [`${verb[0].toUpperCase()}${verb.slice(1)} on ${offer.providerName}`, since && `(first seen ${since.slice(6)})`].filter(Boolean).join(" ");
  return (
    <li className="w-16">
      <a
        href={offer.deepLink}
        target="_blank"
        rel="noopener noreferrer"
        title={title}
        aria-label={title}
        className="group flex flex-col items-center gap-1 text-center"
      >
        <span className="relative grid size-12 place-items-center overflow-hidden rounded-xl bg-surface-2 ring-1 ring-border transition group-hover:ring-2 group-hover:ring-accent">
          {isTmdbPath(offer.logoPath) ? (
            <Image src={tmdbSrc("logo", offer.logoPath)} alt="" fill sizes="48px" className="object-cover" />
          ) : (
            <span className="text-xs font-bold">{initials(offer.providerName)}</span>
          )}
        </span>
        <span className="line-clamp-2 w-full text-[11px] leading-tight text-muted group-hover:text-fg">{offer.providerName}</span>
        {(extra || since) && <span className="text-[10px] font-medium text-accent">{extra || since}</span>}
      </a>
    </li>
  );
}

/** "Available to stream on Netflix and Zee5" / "Available to rent or buy". */
function summary(sections: { verb: string; key: string; offers: Offer[] }[]): string {
  const stream = sections.find((s) => s.key === "stream");
  if (stream) {
    const names = stream.offers.map((o) => o.providerName);
    const list = names.length <= 2 ? names.join(" and ") : `${names.slice(0, 2).join(", ")} and ${names.length - 2} more`;
    const others = sections.filter((s) => s.key !== "stream").map((s) => s.verb);
    return `Available to stream on ${list}${others.length ? `, or ${others.join(" or ")}` : ""}`;
  }
  const verbs = sections.map((s) => s.verb);
  return `Available to ${verbs.length > 1 ? `${verbs.slice(0, -1).join(", ")} or ${verbs.at(-1)}` : verbs[0]}`;
}

/** One icon per provider in a section (the feed can list a provider once per quality). */
function dedupe(offers: Offer[]): Offer[] {
  return [...new Map(offers.map((o) => [o.providerId, o])).values()];
}

function initials(name: string): string {
  return name
    .split(/\s+/)
    .map((w) => w[0])
    .join("")
    .slice(0, 2)
    .toUpperCase();
}
