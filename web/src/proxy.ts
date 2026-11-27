import { NextResponse, type NextRequest } from "next/server";
import { clientIp, take } from "@/lib/rate-limit";

/**
 * Slows down anyone requesting pages or server actions faster than a person could (src/lib/rate-limit.ts): they get 429
 * with Retry-After. Static files, images (place photos too: one
 * results page shows dozens), robots.txt and Next's link prefetches aren't counted (see `matcher`).
 */
export function proxy(request: NextRequest) {
  const verdict = take(clientIp(request.headers), request.headers.get("user-agent"));
  if (verdict.allowed) return NextResponse.next();
  return new NextResponse("Too many requests. Please slow down and try again in a minute.", {
    status: 429,
    headers: { "Retry-After": String(verdict.retryAfterSeconds), "Content-Type": "text/plain; charset=utf-8", "Cache-Control": "no-store" },
  });
}

export const config = {
  matcher: [
    {
      source: "/((?!_next/static|_next/image|place-photo|favicon.ico|icon.svg|robots.txt|.*\\.(?:svg|png|jpg|jpeg|webp|ico|css|js)$).*)",
      missing: [
        { type: "header", key: "next-router-prefetch" },
        { type: "header", key: "purpose", value: "prefetch" },
      ],
    },
  ],
};
