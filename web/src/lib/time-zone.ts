// The viewer's IANA time zone, sent by the browser in a cookie so the server can say "this evening" correctly.
// Shared by the client component that sets it and the server code that reads it.

export const timeZoneCookie = "scoutzo-tz";

/** Old names some browsers still report (from ICU), mapped to the current IANA names. */
const legacyZones: Record<string, string> = {
  "Asia/Calcutta": "Asia/Kolkata",
  "Asia/Katmandu": "Asia/Kathmandu",
  "Asia/Saigon": "Asia/Ho_Chi_Minh",
  "Asia/Rangoon": "Asia/Yangon",
  "America/Buenos_Aires": "America/Argentina/Buenos_Aires",
  "America/Indianapolis": "America/Indiana/Indianapolis",
  "Pacific/Truk": "Pacific/Chuuk",
  "Europe/Kiev": "Europe/Kyiv",
};

export function canonicalTimeZone(zone: string): string {
  return legacyZones[zone] ?? zone;
}

export function isValidTimeZone(value: string | undefined | null): value is string {
  if (!value || value.length > 64) return false;
  try {
    new Intl.DateTimeFormat("en", { timeZone: value });
    return true;
  } catch {
    return false;
  }
}
