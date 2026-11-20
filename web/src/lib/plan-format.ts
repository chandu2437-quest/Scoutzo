// Display helpers for plans. Item times are local wall-clock strings in the plan's time zone
// ("2026-11-21T19:30:00"), so they are formatted from their parts, never through the viewer's clock.

const weekdays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
const months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/** "Sat 22 Nov" from "2026-11-22" (or the date part of a local date-time). */
export function formatDay(isoDate: string): string {
  const [y, m, d] = isoDate.slice(0, 10).split("-").map(Number);
  const weekday = new Date(Date.UTC(y, m - 1, d)).getUTCDay();
  return `${weekdays[weekday]} ${d} ${months[m - 1]}`;
}

/** "7:30 pm" from "2026-11-22T19:30:00". */
export function formatTime(localDateTime: string): string {
  const [h, min] = localDateTime.slice(11, 16).split(":").map(Number);
  return `${h % 12 === 0 ? 12 : h % 12}${min ? `:${String(min).padStart(2, "0")}` : ""} ${h < 12 ? "am" : "pm"}`;
}

/** "Sat 22 Nov" or "Sat 22 – Mon 24 Nov". */
export function formatDateRange(start: string | null | undefined, end: string | null | undefined): string | null {
  if (!start) return null;
  if (!end || end === start) return formatDay(start);
  return `${formatDay(start)} – ${formatDay(end)}`;
}

/** Every date from start to end (inclusive), as yyyy-MM-dd. */
export function datesBetween(start: string, end: string | null | undefined): string[] {
  const out: string[] = [];
  const last = Date.parse(`${end ?? start}T00:00:00Z`);
  for (let t = Date.parse(`${start}T00:00:00Z`); t <= last && out.length < 62; t += 86_400_000) {
    out.push(new Date(t).toISOString().slice(0, 10));
  }
  return out;
}

export function formatMoney(amount: number, currency: string | null | undefined): string {
  if (!currency) return amount.toLocaleString("en", { maximumFractionDigits: 2 });
  try {
    return new Intl.NumberFormat("en", { style: "currency", currency, maximumFractionDigits: amount % 1 === 0 ? 0 : 2 }).format(amount);
  } catch {
    return `${amount} ${currency}`;
  }
}

export const statusLabels: Record<"draft" | "scheduled" | "completed" | "cancelled", string> = {
  draft: "Draft",
  scheduled: "Scheduled",
  completed: "Done",
  cancelled: "Cancelled",
};
