import "server-only";

import { NextResponse } from "next/server";

/**
 * Passes the API's .ics file through as a download. Never cached or indexed (plans are personal; shared links can be
 * revoked); a missing or undated plan becomes a plain 404.
 */
export async function calendarDownload(
  response: Response | null,
): Promise<NextResponse> {
  const headers = {
    "Cache-Control": "private, no-store",
    "X-Robots-Tag": "noindex, nofollow",
    "Referrer-Policy": "no-referrer",
  };
  if (
    !response?.ok ||
    !response.headers.get("content-type")?.startsWith("text/calendar")
  )
    return new NextResponse(
      "This plan can't be added to a calendar (it may have no date yet).",
      {
        status: response?.status === 401 ? 401 : 404,
        headers: { ...headers, "Content-Type": "text/plain; charset=utf-8" },
      },
    );
  return new NextResponse(await response.text(), {
    headers: {
      ...headers,
      "Content-Type": "text/calendar; charset=utf-8",
      "Content-Disposition":
        response.headers.get("content-disposition") ??
        'attachment; filename="plan.ics"',
    },
  });
}
