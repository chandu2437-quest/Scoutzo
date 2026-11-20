// The viewer's IANA time zone, sent by the browser in a cookie so the server can say "this evening" correctly.
// Shared by the client component that sets it and the server code that reads it.

export const timeZoneCookie = "quest-tz";

export function isValidTimeZone(value: string | undefined | null): value is string {
  if (!value || value.length > 64) return false;
  try {
    new Intl.DateTimeFormat("en", { timeZone: value });
    return true;
  } catch {
    return false;
  }
}
