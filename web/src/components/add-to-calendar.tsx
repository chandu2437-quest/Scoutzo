"use client";

type CalendarItem = { id: string; title: string; subtitle: string | null; startsAtUtc: string | null; endsAtUtc: string | null };

/** "20261122T053000Z" from an ISO instant. */
function icsTime(iso: string): string {
  return new Date(iso).toISOString().replace(/[-:]/g, "").replace(/\.\d{3}/, "");
}

function escape(text: string): string {
  return text.replace(/\\/g, "\\\\").replace(/\n/g, "\\n").replace(/[,;]/g, (m) => `\\${m}`);
}

/**
 * Downloads the plan's timed steps as a calendar file (.ics), built in the browser from the plan's UTC instants, so it works
 * with any calendar app. Steps without a time are left out (and the button says so when none have one).
 */
export function AddToCalendar({ planId, title, items, compact = false }: { planId: string; title: string; items: CalendarItem[]; compact?: boolean }) {
  const timed = items.filter((i) => i.startsAtUtc);
  if (timed.length === 0) {
    return compact ? null : <p className="text-xs text-muted">Give a step a time to add the plan to your calendar.</p>;
  }
  const download = () => {
    const stamp = icsTime(new Date().toISOString());
    const events = timed.map((i) => {
      const start = i.startsAtUtc!;
      const end = i.endsAtUtc ?? new Date(new Date(start).getTime() + 60 * 60 * 1000).toISOString();
      return [
        "BEGIN:VEVENT",
        `UID:${i.id}@scoutzo.app`,
        `DTSTAMP:${stamp}`,
        `DTSTART:${icsTime(start)}`,
        `DTEND:${icsTime(end)}`,
        `SUMMARY:${escape(i.title)}`,
        ...(i.subtitle ? [`DESCRIPTION:${escape(`${i.subtitle} · ${title}`)}`] : [`DESCRIPTION:${escape(title)}`]),
        "END:VEVENT",
      ].join("\r\n");
    });
    const ics = ["BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Scoutzo//Plans//EN", "CALSCALE:GREGORIAN", ...events, "END:VCALENDAR"].join("\r\n");
    const url = URL.createObjectURL(new Blob([ics], { type: "text/calendar;charset=utf-8" }));
    const a = Object.assign(document.createElement("a"), { href: url, download: `scoutzo-plan-${planId.slice(0, 8)}.ics` });
    a.click();
    URL.revokeObjectURL(url);
  };
  return (
    <button
      type="button"
      onClick={download}
      className={
        compact
          ? "inline-flex h-8 items-center gap-1.5 rounded-lg border border-border bg-bg/70 px-3 text-[13px] font-semibold hover:border-accent"
          : "inline-flex h-10 w-full items-center justify-center gap-1.5 rounded-lg border border-border bg-bg px-4 text-sm font-medium hover:border-accent"
      }
    >
      {compact ? "📅 Add to calendar" : "Add to calendar (.ics)"}
    </button>
  );
}
