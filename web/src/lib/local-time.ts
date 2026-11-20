import "server-only";

import { cookies } from "next/headers";
import { connection } from "next/server";
import { canonicalTimeZone, isValidTimeZone, timeZoneCookie } from "./time-zone";

/** Used until the browser has sent its time zone. A guess, and labelled as one. */
const defaultZones: Record<string, string> = { IN: "Asia/Kolkata", US: "America/New_York" };

export type ViewerTime = {
  /** The zone from the browser cookie, or null while it is still a guess. */
  browserZone: string | null;
  timeZone: string;
  /** 0 = Sunday ... 6 = Saturday, in the viewer's zone. */
  weekday: number;
  hour: number;
  /** E.g. "Thursday 7 pm". */
  label: string;
};

/** The viewer's local day and hour. Request-time only (reads a cookie and the clock). */
export async function getViewerTime(country: string): Promise<ViewerTime> {
  await connection();
  const cookie = (await cookies()).get(timeZoneCookie)?.value;
  const decoded = cookie ? canonicalTimeZone(decodeURIComponent(cookie)) : null;
  const browserZone = isValidTimeZone(decoded) ? decoded : null;
  const timeZone = browserZone ?? defaultZones[country] ?? "UTC";

  const parts = new Intl.DateTimeFormat("en-US", { timeZone, weekday: "long", hour: "numeric", hourCycle: "h23" }).formatToParts(new Date());
  const weekdayName = parts.find((p) => p.type === "weekday")?.value ?? "Monday";
  const hour = Number(parts.find((p) => p.type === "hour")?.value ?? 12) % 24;
  const weekday = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"].indexOf(weekdayName);
  const hour12 = hour % 12 === 0 ? 12 : hour % 12;

  return { browserZone, timeZone, weekday, hour, label: `${weekdayName} ${hour12} ${hour < 12 ? "am" : "pm"}` };
}

/** Which occasion fits the viewer's local time, with a heading for it. Simple, explicit rules. */
export function occasionForNow({ weekday, hour }: Pick<ViewerTime, "weekday" | "hour">): { occasion: string; heading: string } {
  if (hour >= 22 || hour < 5) return { occasion: "stay-in", heading: "Winding down tonight" };
  const weekend = weekday === 6 || weekday === 0 || (weekday === 5 && hour >= 16);
  if (weekend) return { occasion: "weekend", heading: weekday === 5 ? "Your weekend starts now" : "Ideas for today" };
  return { occasion: "tonight", heading: hour < 16 ? "For this evening" : "Ideas for tonight" };
}
