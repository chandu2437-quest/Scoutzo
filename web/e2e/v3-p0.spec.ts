import AxeBuilder from "@axe-core/playwright";
import { expect, test, type Page } from "@playwright/test";

/**
 * Spec V3 P0 acceptance tests A, B, C and J against the running app (real providers: Google places, MovieGlu's list of
 * films showing). The viewer is in Dallas. Screenshots: docs/screenshots/v3/<name>-<desktop|mobile>.png.
 */
const dallas = { country: "US", region: "TX", regionName: "Texas", city: "Dallas", language: "en", source: "manual" };

test.beforeEach(async ({ context, baseURL }) => {
  const url = baseURL ?? "http://localhost:3000";
  await context.addCookies([
    { name: "scoutzo-location", value: encodeURIComponent(JSON.stringify(dallas)), url },
    { name: "scoutzo-tz", value: encodeURIComponent("America/Chicago"), url },
  ]);
});

const shot = (page: Page, name: string, project: string) =>
  page.screenshot({ path: `../docs/screenshots/v3/${name}-${project}.png`, fullPage: false });

async function noHorizontalOverflow(page: Page) {
  const [scroll, width] = await page.evaluate(() => [document.documentElement.scrollWidth, window.innerWidth]);
  expect(scroll, "page scrolls sideways").toBeLessThanOrEqual(width);
}

test("A: Home → Movie Night shows useful results in one click, no second occasion page", async ({ page }, info) => {
  await page.goto("/");
  await expect(page.getByRole("navigation", { name: "Categories" })).toBeVisible();
  await shot(page, "home", info.project.name);
  await noHorizontalOverflow(page);

  await page.getByRole("link", { name: /movie night/i }).first().click();
  await expect(page).toHaveURL(/\/discover\/movie-night$/);
  await expect(page.getByRole("heading", { name: /^Cinemas/ })).toBeVisible();
  await expect(page.getByRole("heading", { name: /food before or after/i })).toBeVisible();
  await expect(page.getByRole("heading", { name: /in cinemas near you|recent cinema releases/i })).toBeVisible();
  // Results, not another grid of ideas to choose from first.
  await expect(page.getByRole("heading", { name: "Top picks" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Pick" }).first()).toBeVisible();
  await shot(page, "movie-night", info.project.name);
  await noHorizontalOverflow(page);
});

test("B: picking a cinema refreshes food around it without a reload; food first refreshes cinemas", async ({ page }) => {
  await page.goto("/discover/movie-night");
  await page.evaluate(() => localStorage.clear());
  await page.reload();
  await page.evaluate(() => ((window as unknown as { marker: number }).marker = 42));

  const cinemas = page.locator("section", { has: page.getByRole("heading", { name: /^Cinemas/ }) });
  const food = page.locator("section", { has: page.getByRole("heading", { name: /food before or after/i }) });
  await expect(cinemas.getByRole("button", { name: "Pick" }).first()).toBeVisible();
  const cinemaName = (await cinemas.locator("p.font-medium").first().innerText()).trim();
  await cinemas.getByRole("button", { name: "Pick" }).first().click();
  await expect(food.getByText(`Near ${cinemaName}`)).toBeVisible();
  await expect(food.getByRole("button", { name: "Pick" }).first()).toBeVisible();
  expect(await page.evaluate(() => (window as unknown as { marker?: number }).marker)).toBe(42);

  // Start again food-first.
  await page.getByRole("button", { name: /picked ✓/i }).first().click();
  const foodName = (await food.locator("p.font-medium").first().innerText()).trim();
  await food.getByRole("button", { name: "Pick" }).first().click();
  await expect(cinemas.getByText(`Near ${foodName}`)).toBeVisible();
  expect(await page.evaluate(() => (window as unknown as { marker?: number }).marker)).toBe(42);
});

test("C: another area doesn't change the saved city; a locked pick stays, with a distance warning", async ({ page, context }, info) => {
  await page.goto("/discover/movie-night");
  await page.evaluate(() => localStorage.clear());
  await page.reload();
  const cinemas = page.locator("section", { has: page.getByRole("heading", { name: /^Cinemas/ }) });
  const food = page.locator("section", { has: page.getByRole("heading", { name: /food before or after/i }) });
  const openSummary = async () => {
    if (info.project.name === "mobile") await page.getByRole("button", { name: /review/i }).click();
  };
  const closeSummary = async () => {
    if (info.project.name === "mobile") await page.getByRole("button", { name: "Close" }).click();
  };
  const before = (await context.cookies()).find((c) => c.name === "scoutzo-location")?.value;

  // A Dallas cinema, food near it, and the food locked.
  await cinemas.getByRole("button", { name: "Pick", exact: true }).first().click();
  await expect(food.getByRole("button", { name: "Pick", exact: true }).first()).toBeVisible();
  await food.getByRole("button", { name: "Pick", exact: true }).first().click();
  await openSummary();
  await page.getByRole("button", { name: "Lock", exact: true }).locator("visible=true").last().click();
  await closeSummary();

  // Browse cinemas in Fort Worth instead (not saved anywhere) and pick one there.
  await page.getByRole("button", { name: "Another area…" }).click();
  await page.getByLabel("Area, neighbourhood or postcode").fill("Fort Worth, TX");
  await page.getByRole("button", { name: "Go", exact: true }).click();
  await expect(cinemas.getByText("Near Fort Worth, TX")).toBeVisible();
  await expect(cinemas.getByRole("button", { name: "Pick", exact: true }).first()).toBeVisible();
  await cinemas.getByRole("button", { name: "Pick", exact: true }).first().click();

  // The locked food stays, flagged as far from the new cinema.
  await openSummary();
  await expect(page.getByText(/mi from .* \(straight line\)/).locator("visible=true").first()).toBeVisible();
  await expect(page.getByRole("button", { name: /locked · unlock/i }).locator("visible=true")).toBeVisible();
  await shot(page, "movie-night-conflict", info.project.name);
  await closeSummary();

  // The saved city is unchanged, and picks and the lock survive a reload on this device.
  expect((await context.cookies()).find((c) => c.name === "scoutzo-location")?.value).toBe(before);
  await page.reload();
  await openSummary();
  await expect(page.getByRole("button", { name: /locked · unlock/i }).locator("visible=true")).toBeVisible();
});

test("J: keyboard picks work and the workspace has no serious accessibility violations", async ({ page }, info) => {
  await page.goto("/discover/date-night");
  await page.evaluate(() => localStorage.clear());
  await page.reload();
  await page.waitForLoadState("networkidle");
  const pickButton = page.getByRole("button", { name: "Pick", exact: true }).first();
  await expect(pickButton).toBeVisible();
  await pickButton.focus();
  await page.keyboard.press("Enter");
  await expect(page.getByRole("button", { name: /picked ✓/i }).first()).toBeVisible();
  await shot(page, "date-night", info.project.name);
  await noHorizontalOverflow(page);

  const results = await new AxeBuilder({ page: page as never }).withTags(["wcag2a", "wcag2aa", "wcag21aa", "wcag22aa"]).include("main").analyze();
  const serious = results.violations.filter((v) => v.impact === "serious" || v.impact === "critical");
  expect(serious.map((v) => `${v.id}: ${v.nodes.length} × ${v.nodes.slice(0, 3).map((n) => n.target.join(" ")).join(" | ")} — ${v.help}`)).toEqual([]);
});

test("Seasonal home: the holiday campaign shows with its source", async ({ page }, info) => {
  await page.goto("/");
  const season = page.getByRole("region", { name: /long weekend|coming up|day/i }).first();
  await expect(season).toBeVisible();
  await expect(page.getByText(/Dates: .*Nager\.Date/)).toBeVisible();
  await shot(page, "home-season", info.project.name);
});
