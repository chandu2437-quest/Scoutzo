import type { AccessType, ItemAvailability, Offer } from "@/lib/api/availability";
import type { Market } from "@/lib/api/reference";
import { formatDate, formatPrice } from "@/lib/format";
import { CountryPicker } from "./country-picker";
import { ProviderBadge } from "./provider-badge";

const groups: { key: string; label: string; accessTypes: AccessType[] }[] = [
  { key: "stream", label: "Stream", accessTypes: ["subscription"] },
  { key: "free", label: "Free", accessTypes: ["free", "ads"] },
  { key: "rent", label: "Rent", accessTypes: ["rent"] },
  { key: "buy", label: "Buy", accessTypes: ["buy"] },
];

const qualityLabel = { sd: "SD", hd: "HD", uhd: "4K" } as const;

type Props = {
  availability: ItemAvailability;
  market: Market;
  markets: Market[];
  hrefFor: (country: string) => string;
};

export function WhereToWatch({ availability, market, markets, hrefFor }: Props) {
  const offers = availability.offers;
  const isSample = offers.some((o) => o.source === "stub");
  const lastVerified = offers.map((o) => o.lastVerifiedAt).sort().at(-1);
  const sources = [...new Set(offers.map((o) => o.source))];

  return (
    <section aria-labelledby="where-to-watch" className="rounded-xl border border-border bg-surface p-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 id="where-to-watch" className="font-semibold">
          Where to watch in {market.name}
        </h2>
        <CountryPicker markets={markets} current={market.country} hrefFor={hrefFor} />
      </div>

      {isSample && (
        <p className="mt-3 rounded-lg bg-accent/10 px-3 py-2 text-xs text-accent">
          Sample data for the preview: not real availability.
        </p>
      )}

      {offers.length === 0 ? (
        <p className="mt-4 text-sm text-muted">We don&apos;t know of any way to watch this in {market.name} right now.</p>
      ) : (
        <div className="mt-4 space-y-4">
          {groups.map((g) => {
            const groupOffers = offers.filter((o) => g.accessTypes.includes(o.accessType));
            if (groupOffers.length === 0) return null;
            return (
              <div key={g.key}>
                <h3 className="mb-2 text-xs font-semibold uppercase tracking-wider text-muted">{g.label}</h3>
                <ul className="divide-y divide-border rounded-lg border border-border">
                  {groupOffers.map((o) => (
                    <OfferRow key={`${o.providerId}-${o.accessType}-${o.quality}`} offer={o} />
                  ))}
                </ul>
              </div>
            );
          })}
        </div>
      )}

      {lastVerified && (
        <p className="mt-4 text-xs text-muted">
          Source: {sources.join(", ")} · last verified {formatDate(lastVerified.slice(0, 10))}
        </p>
      )}
    </section>
  );
}

function OfferRow({ offer }: { offer: Offer }) {
  return (
    <li className="flex items-center gap-3 p-3">
      <ProviderBadge id={offer.providerId} name={offer.providerName} />
      <div className="min-w-0 flex-1">
        <p className="flex flex-wrap items-center gap-2 text-sm font-medium">
          {offer.providerName}
          {offer.accessType === "ads" && <Tag>With ads</Tag>}
          {offer.quality && <Tag>{qualityLabel[offer.quality]}</Tag>}
          {offer.price != null && offer.currency && (
            <span className="font-semibold text-fg">{formatPrice(offer.price, offer.currency)}</span>
          )}
        </p>
        <p className="mt-0.5 text-xs text-muted">
          <OfferDates offer={offer} />
        </p>
      </div>
      <a
        href={offer.deepLink}
        target="_blank"
        rel="noreferrer"
        className="shrink-0 rounded-lg border border-border px-3 py-1.5 text-xs font-medium hover:border-accent hover:text-accent"
      >
        Open ↗
      </a>
    </li>
  );
}

/** Dates are labelled by how much we trust them: published vs first observed, confirmed vs predicted. */
function OfferDates({ offer }: { offer: Offer }) {
  const leaving =
    offer.leavingOn &&
    (offer.leavingKind === "confirmed" ? (
      <span className="font-medium text-accent">Leaving {formatDate(offer.leavingOn)}</span>
    ) : (
      <span className="text-accent/80" title="Estimated from past patterns; not announced by the provider">
        May leave around {formatDate(offer.leavingOn)} (estimate)
      </span>
    ));

  const since =
    offer.availableFrom &&
    (offer.availableFromKind === "published" ? `Since ${formatDate(offer.availableFrom)}` : `First seen ${formatDate(offer.availableFrom)}`);

  return (
    <>
      {leaving}
      {leaving && since && <span aria-hidden> · </span>}
      {since}
    </>
  );
}

function Tag({ children }: { children: React.ReactNode }) {
  return <span className="rounded bg-surface-2 px-1.5 py-0.5 text-[10px] font-semibold uppercase text-muted">{children}</span>;
}
