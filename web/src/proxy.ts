import { NextResponse, type NextRequest } from "next/server";
import { botMayVisit, clientIp, isBot, isProbe, take, visitLine } from "@/lib/rate-limit";

/**
 * Refuses self-declared bots anywhere robots.txt doesn't allow them (no page work, no API call), and slows down anyone requesting pages or server actions faster than a person could (src/lib/rate-limit.ts): they get 429
 * with Retry-After. Static files, images (place photos too: one
 * results page shows dozens), robots.txt and Next's link prefetches aren't counted (see `matcher`).
 */
export function proxy(request: NextRequest) {
  const userAgent = request.headers.get("user-agent");
  const path = request.nextUrl.pathname;
  // One short line per page request (no IP, ids or query): enough to see who keeps the apps awake.
  console.log(visitLine(request.method, path, userAgent));
  if (isProbe(path)) {
    // A scanner's address (/.env, /wp-admin, *.php): not a page here. No page work, no API call.
    return new NextResponse("Not found.", {
      status: 404,
      headers: { "Content-Type": "text/plain; charset=utf-8", "Cache-Control": "no-store", "X-Robots-Tag": "noindex" },
    });
  }
  if (isBot(userAgent) && !botMayVisit(path)) {
    return new NextResponse("Automated clients may only load the home page. See /robots.txt.", {
      status: 403,
      headers: { "Content-Type": "text/plain; charset=utf-8", "Cache-Control": "no-store", "X-Robots-Tag": "noindex" },
    });
  }
  const verdict = take(clientIp(request.headers), userAgent);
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
