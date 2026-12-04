import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { ChooseCityButton } from "@/components/choose-city-button";
import { TripWorkspace } from "@/components/trip-workspace";
import { getFeatures } from "@/lib/api/context";
import { getLiveData } from "@/lib/api/discovery";
import { getDestinations, getTripOptions } from "@/lib/api/trips";
import { getViewerLocation } from "@/lib/location";
import { parseTripParams, type TripLimits } from "@/lib/trips";

export const metadata: Metadata = { title: "Trips", description: "Places you could go for the days and budget you have." };

type Props = PageProps<"/trips">;

export default function TripsPage(props: Props) {
  return (
    <Suspense fallback={<div className="h-96 animate-pulse rounded-2xl bg-surface" />}>
      <Trips searchParams={props.searchParams} />
    </Suspense>
  );
}

/** Trip discovery (flag V3.Trips). Off, or in a country without trips: the vacation ideas page carries on as before. */
async function Trips({ searchParams }: { searchParams: Props["searchParams"] }) {
  const [params, location, features] = await Promise.all([searchParams, getViewerLocation(), getFeatures()]);
  const options = features.trips ? await getTripOptions(location.country) : null;
  if (!options) {
    return (
      <section className="rounded-xl border border-dashed border-border bg-surface/60 p-5">
        <h1 className="text-lg font-semibold">Trips are coming soon</h1>
        <p className="mt-1 text-sm text-muted">
          Until then, see <Link href="/discover/vacation" className="text-accent underline">getaway ideas</Link>.
        </p>
      </section>
    );
  }

  const [destinations, coverage] = await Promise.all([getDestinations(location.country), getLiveData(location.country)]);
  // Prices are offered only where a price provider is switched on for the country; otherwise the page links out as before.
  const supplies = (capability: string) => coverage?.capabilities.some((c) => c.capability === capability && c.supported) ?? false;
  const limits: TripLimits = {
    currency: options.currency,
    budgetMin: options.budgetMin,
    budgetMax: options.budgetMax,
    budgetStep: options.budgetStep,
    budgetDefault: options.budgetDefault,
    defaultDays: options.defaultDays,
    defaultPeople: options.defaultPeople,
    styles: options.styles.map((s) => s.code),
  };
  const defaultFrom = location.city ?? "";
  const initial = parseTripParams(params, limits, defaultFrom);
  // From the header search ("goa", "trip to munnar"): open the destination of that name, if the catalogue has one.
  const q = (Array.isArray(params.q) ? params.q[0] : params.q)?.toLowerCase().trim().slice(0, 60);
  const named = q && !initial.to ? destinations.find((d) => q === d.name.toLowerCase()) ?? destinations.find((d) => q.includes(d.name.toLowerCase())) : null;
  if (named) redirect(`/trips?to=${named.slug}`);
  return (
    <>
      {!location.city && (
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-xl border border-border bg-surface p-3 text-sm">
          <span>Choose your city to start trips from there, or type one in the From box.</span>
          <ChooseCityButton />
        </div>
      )}
      <TripWorkspace
        initial={initial}
        defaultFrom={defaultFrom}
        limits={limits}
        styles={options.styles}
        modes={options.modes}
        cities={destinations.map((d) => ({ slug: d.slug, name: d.name, region: d.region, airport: d.airport?.code ?? null }))}
        country={location.country}
        prices={{ flights: supplies("flightFares"), hotels: supplies("hotelPrices") }}
      />
    </>
  );
}
