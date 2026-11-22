import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // A self-contained server for the Docker image (web/Dockerfile).
  output: "standalone",
  cacheComponents: true,
  // No Next.js dev-tools badge in the corner (development only anyway).
  devIndicators: false,
  partialPrefetching: true,
  images: {
    // Posters and backdrops load straight from TMDB's image CDN at the nearest published size,
    // instead of being re-encoded by the Next.js server. See src/lib/tmdb-image-loader.ts.
    loader: "custom",
    loaderFile: "./src/lib/tmdb-image-loader.ts",
  },
  // Shared plans (/p/<token>) and personal invites (/i/<token>): the token is the permission, so it must not leak through Referer headers, caches or search
  // engines; a revoked link must stop working on the next request.
  async headers() {
    return [
      {
        source: "/p/:token*",
        headers: [
          { key: "Referrer-Policy", value: "no-referrer" },
          { key: "Cache-Control", value: "private, no-store" },
          { key: "X-Robots-Tag", value: "noindex, nofollow" },
        ],
      },
      {
        source: "/i/:token*",
        headers: [
          { key: "Referrer-Policy", value: "no-referrer" },
          { key: "Cache-Control", value: "private, no-store" },
          { key: "X-Robots-Tag", value: "noindex, nofollow" },
        ],
      },
    ];
  },
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
