import { defineConfig, devices } from "@playwright/test";

/**
 * End-to-end checks against a running app (spec V3 acceptance tests). Start the API (`dotnet run --project
 * src/Host/Scoutzo.Api`) and the web app (`npm run dev`) first; E2E_BASE_URL points elsewhere. Uses the installed Chrome.
 * Screenshots go to docs/screenshots/v3.
 */
export default defineConfig({
  testDir: "e2e",
  timeout: 60_000,
  expect: { timeout: 20_000 },
  fullyParallel: false,
  workers: 1,
  reporter: [["list"]],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? "http://localhost:3000",
    channel: "chrome",
    trace: "retain-on-failure",
    // Headless Chrome's own user agent counts as a bot in src/proxy.ts (20 requests a minute); use a normal one.
    userAgent: "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
  },
  projects: [
    { name: "desktop", use: { viewport: { width: 1440, height: 900 } } },
    { name: "mobile", use: {
        ...devices["Pixel 7"],
        viewport: { width: 390, height: 844 },
        channel: "chrome",
        userAgent: "Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36",
      } },
  ],
});
