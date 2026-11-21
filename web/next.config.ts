import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // A self-contained server for the Docker image (web/Dockerfile).
  output: "standalone",
  cacheComponents: true,
  partialPrefetching: true,
  images: {
    // Posters and backdrops load straight from TMDB's image CDN at the nearest published size,
    // instead of being re-encoded by the Next.js server. See src/lib/tmdb-image-loader.ts.
    loader: "custom",
    loaderFile: "./src/lib/tmdb-image-loader.ts",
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
