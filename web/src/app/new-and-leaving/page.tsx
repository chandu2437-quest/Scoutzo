import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { CountryPicker } from "@/components/country-picker";
import { ProviderBadge } from "@/components/provider-badge";
import { getAvailabilityChanges, type AvailabilityChange, type AvailabilityChangeType } from "@/lib/api/availability";
import { resolveMarket } from "@/lib/api/reference";
import { getViewerLocation } from "@/lib/location";
import { formatShortDate } from "@/lib/format";

export const metadata: Metadata = { title: "New & leaving" };

const tabs: { label: string; type?: AvailabilityChangeType }[] = [
  { label: "All" },
  { label: "New", type: "added" },
  { label: "Leaving soon", type: "leaving" },
];

const dateKindLabel: Record<AvailabilityChange["dateKind"], string> = {
  published: "announced",
  firstObserved: "first seen",
  confirmed: "confirmed",
  predicted: "estimate",
};

export default function NewAndLeavingPage(props: PageProps<"/new-and-leaving">) {
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">New &amp; leaving</h1>
      </div>
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading changes" />}>
        <Changes searchParams={props.searchParams} />
      </Suspense>
    </div>
  );
}

function href(country: string, type?: AvailabilityChangeType, page?: number) {
  const q = new URLSearchParams({ country });
  if (type) q.set("type", type);
  if (page && page > 1) q.set("page", String(page));
  return `/new-and-leaving?${q}`;
}

async function Changes({ searchParams }: Pick<PageProps<"/new-and-leaving">, "searchParams">) {
  // Read the request first so no API call runs during prerendering (builds must not need the API).
  const params = await searchParams;
  const { markets, country: viewerCountry } = await getViewerLocation();
  const market = resolveMarket(markets, params.country ?? viewerCountry);
  if (!market) return null;

  const rawType = Array.isArray(params.type) ? params.type[0] : params.type;
  const type = tabs.find((t) => t.type === rawType)?.type;
  const page = Math.max(1, Number.parseInt(String(params.page ?? "1"), 10) || 1);
  const data = await getAvailabilityChanges({ country: market.country, type, page });
  const totalPages = Math.max(1, Math.ceil(data.totalCount / data.pageSize));

  return (
    <section className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <nav aria-label="Change type" className="flex gap-1">
          {tabs.map((t) => (
            <Link
              key={t.label}
              href={href(market.country, t.type)}
              aria-current={t.type === type ? "page" : undefined}
              className={`rounded-full px-3 py-1.5 text-sm ${t.type === type ? "bg-surface-2 font-medium text-fg" : "text-muted hover:text-fg"}`}
            >
              {t.label}
            </Link>
          ))}
        </nav>
        <CountryPicker markets={markets} current={market.country} hrefFor={(c) => href(c, type)} />
      </div>

      {data.items.length === 0 ? (
        <p className="rounded-xl border border-border bg-surface p-10 text-center text-sm text-muted">
          {type === "leaving"
            ? `Leaving dates aren't announced in our streaming data for ${market.name}, so we don't guess them.`
            : `No new arrivals noticed in ${market.name} in the last 30 days. We notice a title arriving on a service when we check it (at most daily).`}
        </p>
      ) : (
        <ul className="divide-y divide-border rounded-xl border border-border bg-surface">
          {data.items.map((c) => (
            <ChangeRow key={`${c.itemId}-${c.providerId}-${c.changeType}-${c.effectiveDate}`} change={c} country={market.country} />
          ))}
        </ul>
      )}

      {totalPages > 1 && (
        <nav aria-label="Pagination" className="flex items-center justify-center gap-3 text-sm">
          {page > 1 && (
            <Link href={href(market.country, type, page - 1)} className="rounded-lg border border-border px-3 py-1.5 hover:border-accent">
              ← Previous
            </Link>
          )}
          <span className="text-muted">
            Page {page} of {totalPages}
          </span>
          {page < totalPages && (
            <Link href={href(market.country, type, page + 1)} className="rounded-lg border border-border px-3 py-1.5 hover:border-accent">
              Next →
            </Link>
          )}
        </nav>
      )}
    </section>
  );
}

function ChangeRow({ change, country }: { change: AvailabilityChange; country: string }) {
  const leaving = change.changeType === "leaving";
  return (
    <li className="flex items-center gap-4 p-4">
      <div className="w-20 shrink-0 text-center">
        <p className="text-sm font-semibold">{formatShortDate(change.effectiveDate)}</p>
        <p className="text-[11px] text-muted">{dateKindLabel[change.dateKind]}</p>
      </div>
      <ProviderBadge id={change.providerId} name={change.providerName} />
      <div className="min-w-0 flex-1">
        <Link href={`/title/${change.itemId}?country=${country}`} className="line-clamp-1 font-medium hover:text-accent">
          {change.title}
        </Link>
        <p className="text-xs text-muted">{change.providerName}</p>
      </div>
      <span
        className={`shrink-0 rounded-full px-2.5 py-1 text-xs font-medium ${
          leaving ? "bg-accent/15 text-accent" : "bg-emerald-500/15 text-emerald-500"
        }`}
      >
        {leaving ? "Leaving" : "New"}
      </span>
    </li>
  );
}
