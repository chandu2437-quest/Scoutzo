"use client";

import { useEffect, useRef, useState, useTransition } from "react";
import { findShowtimes, getBookingLink, type ShowtimesResponse } from "@/app/actions/showtimes";
import { formatDay, formatTime } from "@/lib/plan-format";
import { AddToPlan, type PlanOption } from "./add-to-plan";
import { allowedPosition } from "./home-places";
import { cached, distanceLabel } from "./idea-places";
import { LoadError } from "./load-error";
import { ExternalIcon } from "@/components/icons";

type Selected = { cinemaId: string; cinemaName: string; format: string; start: string; end: string | null };

/** How many days the date strip offers (the API allows today + 13). */
const days = 7;

/** "yyyy-MM-dd" in the browser's zone, `offset` days from today. */
function localDate(offset: number): string {
  const d = new Date();
  d.setDate(d.getDate() + offset);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

/**
 * Showtimes near you (spec v1.1 §11): a date strip, then each cinema showing the movie (nearest first) with its formats and
 * start times as choices. Picking one shows what was picked with "Book on …" (the provider's booking page, resolved when
 * clicked; payment happens there and nothing is recorded as bought) and "Add to plan" (a timed step at that cinema).
 * No ticket prices: the feed has none, so the booking site shows them. Loads when scrolled into view; tab-cached per date.
 */
export function ShowtimesPanel({
  titleId,
  movieTitle,
  country,
  plans,
  showtimesSearch,
}: {
  titleId: string;
  movieTitle: string;
  country: string;
  /** The viewer's draft/upcoming plans; null when signed out. */
  plans: PlanOption[] | null;
  showtimesSearch: string;
}) {
  const ref = useRef<HTMLElement>(null);
  const [visible, setVisible] = useState(false);
  const [dates] = useState(() => Array.from({ length: days }, (_, i) => localDate(i)));
  const [date, setDate] = useState(dates[0]);
  const [answer, setAnswer] = useState<ShowtimesResponse | null | "loading">("loading");
  const [attempt, setAttempt] = useState(0);
  const [selected, setSelected] = useState<Selected | null>(null);
  const [booking, setBooking] = useState<string | null>(null);
  const [pending, start] = useTransition();

  useEffect(() => {
    const node = ref.current;
    if (!node) return;
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) {
          setVisible(true);
          observer.disconnect();
        }
      },
      { rootMargin: "200px 0px" },
    );
    observer.observe(node);
    return () => observer.disconnect();
  }, []);

  useEffect(() => {
    if (!visible) return;
    let cancelled = false;
    (async () => {
      const position = await allowedPosition();
      const key = JSON.stringify(["showtimes", titleId, date, position, attempt]);
      const result = await cached(key, () =>
        findShowtimes({ itemId: titleId, date, latitude: position?.latitude ?? null, longitude: position?.longitude ?? null }),
      );
      if (!cancelled) setAnswer(result);
    })();
    return () => {
      cancelled = true;
    };
  }, [visible, titleId, date, attempt]);

  const pickDate = (next: string) => {
    if (next === date) return;
    // A screening on another date isn't the same choice.
    setSelected(null);
    setBooking(null);
    setAnswer("loading");
    setDate(next);
  };
  const retry = () => {
    setAnswer("loading");
    setAttempt((a) => a + 1);
  };

  const result = answer === "loading" || answer === null ? null : answer;
  const book = () => {
    if (!selected || !result?.filmId || result.searchLatitude == null || result.searchLongitude == null) return;
    const { searchLatitude: latitude, searchLongitude: longitude, filmId } = result;
    start(async () => {
      setBooking(null);
      const link = await getBookingLink({ filmId, cinemaId: selected.cinemaId, date, start: selected.start, latitude, longitude });
      if (link?.url) {
        setBooking(`Opening ${link.provider ?? "the booking site"}…`);
        window.location.assign(link.url);
      } else {
        setBooking(link?.note ?? "The booking link couldn't be loaded right now. Please try again.");
      }
    });
  };

  return (
    <section ref={ref} aria-labelledby="showtimes" className="flex min-w-0 flex-col gap-3 rounded-2xl border border-border bg-surface p-4">
      <div className="flex flex-wrap items-center gap-2">
        <h2 id="showtimes" className="text-base font-semibold tracking-tight">
          Showtimes {result?.near ?? "near you"}
        </h2>
        {result?.isTestData && (
          <span className="rounded-full bg-accent/10 px-2 py-0.5 text-[11px] font-semibold text-accent" title="The provider's sandbox: placeholder cinemas and times">
            Test data
          </span>
        )}
      </div>

      {/* Date strip: scrolls sideways on phones. */}
      <div role="radiogroup" aria-label="Date" className="-mx-1 flex gap-1.5 overflow-x-auto px-1 pb-1">
        {dates.map((d, i) => (
          <button
            key={d}
            type="button"
            role="radio"
            aria-checked={d === date}
            onClick={() => pickDate(d)}
            className={`flex h-11 shrink-0 flex-col items-center justify-center rounded-lg border px-3 text-xs leading-tight ${
              d === date ? "border-accent bg-accent text-accent-fg" : "border-border bg-bg hover:border-accent"
            }`}
          >
            <span className="font-semibold">{i === 0 ? "Today" : i === 1 ? "Tomorrow" : formatDay(d).split(" ")[0]}</span>
            <span className={d === date ? "" : "text-muted"}>{formatDay(d).split(" ").slice(1).join(" ")}</span>
          </button>
        ))}
      </div>

      {answer === null ? (
        <LoadError message="Showtimes couldn't be loaded right now." onRetry={retry} />
      ) : result === null ? (
        <div aria-label="Loading showtimes" className="space-y-2">
          {[0, 1, 2].map((i) => (
            <div key={i} className="h-16 animate-pulse rounded-lg bg-surface-2" />
          ))}
        </div>
      ) : result.cinemas.length === 0 ? (
        <div className="space-y-2 text-sm">
          <p className="text-muted">{result.note ?? `No showtimes for ${movieTitle} on this date.`}</p>
          <p>
            Try another date, or{" "}
            <a href={showtimesSearch} target="_blank" rel="noopener noreferrer" className="font-medium text-accent hover:underline">
              search showtimes on the web <ExternalIcon />
            </a>
          </p>
        </div>
      ) : (
        <ul className="space-y-3">
          {result.cinemas.map((c) => (
            <li key={c.id} className="space-y-1.5 rounded-xl border border-border bg-bg p-3">
              <div className="min-w-0">
                <p className="truncate font-semibold">{c.name}</p>
                {(c.address || c.distanceMeters != null) && (
                  <p className="truncate text-xs text-muted">
                    {[c.address, c.distanceMeters != null ? distanceLabel(c.distanceMeters, country) : null].filter(Boolean).join(" · ")}
                  </p>
                )}
              </div>
              {c.formats.map((f) => (
                <div key={f.name} className="space-y-1">
                  <p className="text-xs font-medium text-muted">{f.name}</p>
                  <div role="radiogroup" aria-label={`${c.name}, ${f.name} showtimes`} className="flex flex-wrap gap-1.5">
                    {f.times.map((t) => {
                      const on = selected?.cinemaId === c.id && selected.format === f.name && selected.start === t.start;
                      return (
                        <button
                          key={t.start}
                          type="button"
                          role="radio"
                          aria-checked={on}
                          onClick={() => {
                            setBooking(null);
                            setSelected(on ? null : { cinemaId: c.id, cinemaName: c.name, format: f.name, start: t.start, end: t.end });
                          }}
                          className={`h-11 min-w-[4.5rem] rounded-lg border px-3 text-sm font-medium ${
                            on ? "border-accent bg-accent text-accent-fg" : "border-border hover:border-accent"
                          }`}
                        >
                          {formatTime(`${date}T${t.start}`)}
                        </button>
                      );
                    })}
                  </div>
                </div>
              ))}
            </li>
          ))}
        </ul>
      )}

      {/* The chosen screening, with its two actions; sticky on phones so it stays in reach while scrolling cinemas. */}
      {selected && result?.filmId && (
        <div className="sticky bottom-2 z-10 space-y-2 rounded-xl border border-accent/40 bg-surface p-3 shadow-lg" aria-live="polite">
          <p className="text-sm">
            <span className="font-semibold">
              {formatDay(date)}, {formatTime(`${date}T${selected.start}`)}
            </span>{" "}
            · {selected.format} · {selected.cinemaName}
          </p>
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={book}
              disabled={pending}
              className="inline-flex h-11 items-center rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60"
            >
              {pending ? "Checking…" : <>Book on {result.provider ?? "provider"} <ExternalIcon /></>}
            </button>
            <AddToPlan
              item={{
                type: "showtime",
                titleId,
                movieTitle,
                cinemaName: selected.cinemaName,
                date,
                start: selected.start,
                end: selected.end,
                provider: result.provider ?? "the provider",
              }}
              occasion="movie-night"
              returnTo={`/title/${titleId}`}
              plans={plans}
              openUp
            />
          </div>
          <p className="text-xs text-muted">
            {booking ?? "Ticket prices and payment are on the booking site; Scoutzo doesn't record a purchase."}
          </p>
        </div>
      )}

      {result && (
        <p className="text-[11px] text-muted">
          {result.attribution ?? `Showtimes from ${result.provider}`}
          {result.checkedAt ? ` · checked ${new Date(result.checkedAt).toLocaleTimeString([], { hour: "numeric", minute: "2-digit" })}` : ""}
          {" · Times can change: confirm with the cinema."}
        </p>
      )}
    </section>
  );
}
