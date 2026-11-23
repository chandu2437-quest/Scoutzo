import type { MetadataRoute } from "next";

/**
 * robots.txt. Scoutzo is a preview, and almost every page is built per request from the API and paid providers (TMDB,
 * Google Places, showtimes), so crawlers are asked to stay off everything but the home page. Without this file (Nov 2026)
 * steady crawler traffic kept the serverless database awake around the clock and used up its free monthly allowance.
 * Open up sections (e.g. /movies, /title/) here once pages are cached well enough to be crawled cheaply.
 */
export default function robots(): MetadataRoute.Robots {
  return {
    rules: [{ userAgent: "*", allow: "/$", disallow: "/" }],
  };
}
