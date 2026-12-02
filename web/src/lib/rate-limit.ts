/**
 * A per-visitor request budget for the web server (see src/proxy.ts): fixed one-minute windows per IP, kept in this
 * process's memory (each replica counts its own visitors; nothing is stored or logged). People clicking around stay far
 * below the limits; crawlers and scripts that request pages several times a second are slowed down with 429s instead of
 * pinning every replica and keeping the database awake.
 */

/** Requests per minute for a browser. Pages trigger a few server actions each (places, ideas, showtimes). */
export const visitorLimit = 120;
/** Requests per minute for self-declared bots and scripts. */
export const botLimit = 20;

const windowMs = 60_000;
const maxTracked = 10_000;
const bot = /bot|crawl|spider|slurp|scrape|fetch|python|curl|wget|httpclient|go-http|java\/|headless|phantom/i;

/** Self-declared bots and scripts (and requests with no user agent at all). */
export function isBot(userAgent: string | null): boolean {
  return !userAgent || bot.test(userAgent);
}

/**
 * Pages a self-declared bot may load: the home page (all robots.txt allows), About, and shared plan and invitation
 * links (so chat apps can show a preview). Everything else is refused before any page work starts: crawlers that ignore
 * robots.txt were waking the API and the database around the clock (Dec 2026).
 */
export function botMayVisit(path: string): boolean {
  return path === "/" || path === "/about" || path.startsWith("/p/") || path.startsWith("/i/");
}

const probeFolders = new Set([
  "wp-admin", "wp-content", "wp-includes", "wp-json", "cgi-bin", "actuator", "vendor", "_profiler", "phpmyadmin", "pma",
  "admin", "administrator", "graphql", "rails", "config", "env", "upload", "uploads", "api", "backup", "backups", "debug",
  "console", "server-status", "telescope", "owa", "autodiscover",
]);
const probeFile = /\.(?:php\d?|aspx?|jspx?|cgi|env|sql|bak|old|zip|t?gz|ya?ml|ini|log|pem|key)$/i;

/**
 * Addresses only vulnerability scanners ask for (WordPress, `.env`, `.git`, `*.php`, …): none is a page here. They are
 * answered with a bare 404 before any page work, so a scan (some pose as browsers) doesn't start the API or render the
 * not-found page hundreds of times. A person's mistyped address still gets the normal not-found page.
 */
export function isProbe(path: string): boolean {
  const segments = path.toLowerCase().split("/").filter(Boolean);
  if (segments.length === 0) return false;
  if (segments.some((s) => s.startsWith(".") && s !== ".well-known")) return true;
  return probeFolders.has(segments[0]) || probeFile.test(segments[segments.length - 1]);
}

/**
 * What a request is logged as: the first path segment only ("/title/*"), never ids, tokens or query strings, and for a
 * bot the start of its user agent (a product name, not personal data). No IP.
 */
export function visitLine(method: string, path: string, userAgent: string | null): string {
  const first = path.split("/")[1] ?? "";
  const shape = first === "" ? "/" : path.split("/").length > 2 ? `/${first}/*` : `/${first}`;
  const who = isBot(userAgent) ? `bot ${JSON.stringify((userAgent ?? "").slice(0, 60))}` : "person";
  return `visit ${method} ${shape} ${who}`;
}

type Window = { start: number; count: number };
const windows = new Map<string, Window>();

export type Verdict = { allowed: true } | { allowed: false; retryAfterSeconds: number };

/** Counts one request for `ip` and says whether it is within its budget. Unknown IPs are never limited. */
export function take(ip: string | null, userAgent: string | null, now = Date.now()): Verdict {
  if (!ip) return { allowed: true };
  const limit = isBot(userAgent) ? botLimit : visitorLimit;
  const key = `${limit}:${ip}`;
  let w = windows.get(key);
  if (!w || now - w.start >= windowMs) {
    if (windows.size >= maxTracked) prune(now);
    w = { start: now, count: 0 };
    windows.set(key, w);
  }
  w.count++;
  return w.count <= limit ? { allowed: true } : { allowed: false, retryAfterSeconds: Math.max(1, Math.ceil((w.start + windowMs - now) / 1000)) };
}

/** Drops finished windows; if that frees nothing (a flood of new IPs), starts over rather than growing without bound. */
function prune(now: number) {
  for (const [key, w] of windows) if (now - w.start >= windowMs) windows.delete(key);
  if (windows.size >= maxTracked) windows.clear();
}

/** The caller's IP: the first X-Forwarded-For hop (set by the Container Apps ingress), else X-Real-IP. */
export function clientIp(headers: Headers): string | null {
  const forwarded = headers.get("x-forwarded-for")?.split(",")[0]?.trim();
  return forwarded || headers.get("x-real-ip")?.trim() || null;
}
