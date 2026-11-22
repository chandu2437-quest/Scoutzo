import type { NextRequest } from "next/server";
import { calendarDownload } from "@/lib/calendar-download";

const baseUrl = process.env.SCOUTZO_API_URL ?? "http://localhost:5080";
const tokenPattern = /^[A-Za-z0-9_-]{22,43}$/;

/** A shared plan as an .ics download, for anyone with the link (no notes; no sign-in). */
export async function GET(
  _request: NextRequest,
  { params }: { params: Promise<{ token: string }> },
) {
  const { token } = await params;
  const response = tokenPattern.test(token)
    ? await fetch(new URL(`/api/shared/plans/${token}/calendar`, baseUrl), {
        cache: "no-store",
      }).catch(() => null)
    : null;
  return calendarDownload(response);
}
