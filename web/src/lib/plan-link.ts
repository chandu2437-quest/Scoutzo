/**
 * Links that open an idea page and start planning it at once ("one tap, results immediately"): `?plan=1` plus optional
 * choices. The idea page checks every value; anything unexpected is ignored.
 */
export function planLink(
  ideaId: string,
  choices: { from?: string | null; date?: string | null; start?: string | null; title?: string | null; people?: number | null } = {},
): string {
  const query = new URLSearchParams({ plan: "1" });
  if (choices.from) query.set("from", choices.from);
  if (choices.date) query.set("date", choices.date);
  if (choices.start) query.set("start", choices.start);
  if (choices.title) query.set("title", choices.title);
  if (choices.people) query.set("people", String(choices.people));
  return `/experiences/${ideaId}?${query.toString()}#plan`;
}

/** "YYYY-MM-DD" in a zone. */
export function localDate(timeZone: string, at: Date = new Date()): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone, year: "numeric", month: "2-digit", day: "2-digit" }).format(at);
}

/** Weekend plans: today on Saturday or Sunday, otherwise the coming Saturday (always within the 6-day forecast range). */
export function weekendDate(timeZone: string, weekday: number, now: number = Date.now()): string {
  const days = weekday === 6 || weekday === 0 ? 0 : 6 - weekday;
  return localDate(timeZone, new Date(now + days * 86_400_000));
}

/** From this local hour, "Plan it now" plans for tomorrow (most plans can't start this late). */
export const LateHour = 22;

/** This time tomorrow (for dates in a zone). */
export function tomorrow(now: number = Date.now()): Date {
  return new Date(now + 86_400_000);
}
