import type { NextRequest } from "next/server";
import { sessionRaw } from "@/lib/api/session";
import { calendarDownload } from "@/lib/calendar-download";

const uuid = /^[0-9a-f-]{36}$/i;

/** The signed-in owner's plan as an .ics download (with step notes). */
export async function GET(
  _request: NextRequest,
  { params }: { params: Promise<{ id: string }> },
) {
  const { id } = await params;
  return calendarDownload(
    uuid.test(id) ? await sessionRaw(`/api/plans/${id}/calendar`) : null,
  );
}
