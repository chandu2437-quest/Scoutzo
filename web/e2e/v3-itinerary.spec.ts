import AxeBuilder from "@axe-core/playwright";
import { expect, test, type Page } from "@playwright/test";

/**
 * Spec V3 P1 (flag V3.Trips): acceptance test F against the running app with the real providers. A four-day road trip
 * has the journeys out and back, three nights, meals, things to see, the hops between them and a full cost breakdown in
 * which a missing price is never a zero; a stop can be replaced or locked; the trip is saved as a multi-day plan.
 * One itinerary costs four places searches (kept a few minutes by the API) and one route.
 * Screenshots: docs/screenshots/v3/trip-itinerary*-<desktop|mobile>.png.
 */
const dallas = { country: "US", region: "TX", regionName: "Texas", city: "Dallas", language: "en", source: "manual" };

test.beforeEach(async ({ page, baseURL }) => {
  const url = baseURL ?? "http://localhost:3000";
  await page.context().addCookies([
    { name: "scoutzo-location", value: encodeURIComponent(JSON.stringify(dallas)), url },
    { name: "scoutzo-tz", value: encodeURIComponent("America/Chicago"), url },
  ]);
});

const shot = (page: Page, name: string, project: string, fullPage = false) =>
  page.screenshot({ path: `../docs/screenshots/v3/${name}-${project}.png`, fullPage });

async function noHorizontalOverflow(page: Page) {
  const [scroll, width] = await page.evaluate(() => [document.documentElement.scrollWidth, window.innerWidth]);
  expect(scroll, "page scrolls sideways").toBeLessThanOrEqual(width);
}

const line = (page: Page, slot: string) => page.locator(`[data-slot="${slot}"]`);

test("F: a four-day trip has the journeys, three nights, meals, sights, hops and a full cost breakdown; replace, lock and save", async ({ page }, info) => {
  test.setTimeout(120_000);
  await page.goto("/trips?days=4&people=4&mode=drive&to=austin");
  await expect(page.getByRole("heading", { name: "Austin", level: 2 })).toBeVisible();
  // The drive is a real route when the routing provider answers, otherwise a labelled estimate.
  await expect(page.getByLabel("Getting there and costs").getByText(/by road \(.+ route\)|in a straight line/)).toBeVisible();

  // The suggested plan builds as soon as the destination opens.
  const itinerary = page.getByRole("region", { name: "Suggested plan" });
  await expect(itinerary).toBeVisible({ timeout: 45_000 });
  await expect(page.getByRole("heading", { name: "Trip outline" })).toHaveCount(0);
  await expect(itinerary.getByText(/\(no date chosen: the next Saturday\) · 4 people/)).toBeVisible();

  // Four days; day 1 goes out, with times.
  await expect(itinerary.getByRole("tab")).toHaveCount(4);
  await expect(line(page, "d1-out")).toContainText(/8 am to \d+(:\d\d)? (am|pm) · Drive to Austin/);
  await expect(line(page, "d1-out")).toContainText(/route\)|estimate from distance\)/);
  await expect(line(page, "d1-checkin")).toContainText("Check in");
  await expect(line(page, "d1-dinner").getByRole("link")).toHaveAttribute("href", /google\.com\/maps|maps\.google/);

  // Three nights at a real stay whose price is not invented.
  const side = page.getByLabel("Stay and costs");
  await expect(side.getByText("Stay · 3 nights")).toBeVisible();
  await expect(side.getByText(/The hotel's own check-in and check-out times, price and availability aren't known to us/)).toBeVisible();
  await expect(side.getByRole("link", { name: /Booking\.com/ })).toHaveAttribute("href", /booking\.com\/searchresults/);

  // A full day: breakfast, a morning, lunch, an afternoon and dinner, each a real place with its hours checked.
  await itinerary.getByRole("tab", { name: /Day 2/ }).click();
  for (const slot of ["d2-breakfast", "d2-morning", "d2-lunch", "d2-afternoon", "d2-dinner"]) {
    await expect(line(page, slot).getByRole("link")).toBeVisible();
    await expect(line(page, slot)).toContainText(/Open then|Hours not published/);
  }
  await expect(line(page, "d2-lunch")).toContainText(/\d+ min (walk|drive).*\(estimate\)/);
  await expect(itinerary.getByText(/Places and opening hours from /)).toBeVisible();

  // The cost breakdown: fuel estimated, the rest either from the provider or "Not priced yet"; never a zero.
  await expect(side.getByText("Cost breakdown · whole group")).toBeVisible();
  const costs = side.getByRole("list", { name: "Costs" }).getByRole("listitem");
  await expect(costs.filter({ hasText: "Fuel" })).toContainText(/\$\d+.*\(estimate\)/);
  await expect(costs.filter({ hasText: "Stay" })).toContainText("Not priced yet");
  await expect(costs.filter({ hasText: "Activities" })).toContainText("Not priced yet");
  await expect(costs.filter({ hasText: "Tolls and parking" })).toContainText("Not priced yet");
  await expect(costs.filter({ hasText: "Food" })).toContainText(/\$\d+|Not priced yet/);
  await expect(side.getByRole("list", { name: "Costs" })).not.toContainText(/\$0(?![\d,.])/);
  await expect(side.getByText(/Known so far: \$[\d,]+/)).toBeVisible();
  await expect(side.getByText(/not included: .*stay/)).toBeVisible();
  // Live prices decide which of the three honest lines shows: never "fits your budget".
  await expect(side.getByText(/This isn't a total, so it can't say whether the trip fits\.|already above your \$[\d,]+ budget/)).toBeVisible();
  await expect(side.getByText(/fits your budget|within your budget/i)).toHaveCount(0);
  await shot(page, "trip-itinerary", info.project.name);
  await shot(page, "trip-itinerary-full", info.project.name, true);
  await noHorizontalOverflow(page);

  // Lock dinner, then replace lunch: lunch changes, dinner and everything on other days stay.
  const dinner = await line(page, "d2-dinner").getByRole("link").innerText();
  const lunch = await line(page, "d2-lunch").getByRole("link").innerText();
  await line(page, "d2-dinner").getByRole("button", { name: "Lock" }).click();
  await expect(line(page, "d2-dinner").getByText("Locked")).toBeVisible();
  await line(page, "d2-lunch").getByRole("button", { name: "Replace" }).click();
  const options = line(page, "d2-lunch").getByRole("list", { name: "Other places for lunch" }).getByRole("button");
  const picked = (await options.first().locator("span").first().innerText()).trim();
  await options.first().click();
  await expect(line(page, "d2-lunch").getByRole("link")).toHaveText(picked);
  await expect(itinerary).toHaveAttribute("aria-busy", "false");
  await expect(line(page, "d2-lunch").getByText("Locked")).toBeVisible();
  await expect(line(page, "d2-dinner").getByRole("link")).toHaveText(dinner);
  await expect(itinerary.getByRole("link", { name: lunch })).toHaveCount(0);

  // The last day comes home.
  await itinerary.getByRole("tab", { name: /Day 4/ }).click();
  await expect(line(page, "d4-checkout")).toContainText("Check out");
  await expect(line(page, "d4-home")).toContainText("Drive home to Dallas");

  // Accessibility of the itinerary itself.
  await page.evaluate(() => window.scrollTo(0, 0));
  const axe = await new AxeBuilder({ page: page as never }).withTags(["wcag2a", "wcag2aa", "wcag22aa"]).include('[aria-labelledby="trip-itinerary"]').analyze();
  const serious = axe.violations.filter((v) => v.impact === "serious" || v.impact === "critical");
  expect(serious.map((v) => `${v.id}: ${v.nodes[0]?.html.slice(0, 120)} @ ${v.nodes[0]?.target.join(" ")}`)).toEqual([]);

  // Saving hands the days to the Plan Builder as one multi-day draft (kept on this device until saved).
  await itinerary.getByRole("button", { name: "Save as a plan" }).click();
  await expect(page).toHaveURL(/\/plans\/new/);
  await expect(page.getByText("Drive to Austin").first()).toBeVisible();
  await expect(page.getByText("Drive home to Dallas").first()).toBeVisible();
  await expect(page.getByText(picked).first()).toBeVisible();
  // Steps after the first day say which day they are on.
  await expect(page.getByText(/^(Sun|Mon|Tue|Wed|Thu|Fri|Sat) \d+ \w{3}, /).first()).toBeVisible();
  await expect(page.locator('input[value="4 days in Austin"]').or(page.getByText("4 days in Austin")).first()).toBeVisible();
  await shot(page, "trip-plan-builder", info.project.name);

  // Acceptance I: a guest is asked to sign in when saving, and the draft is still on this device afterwards.
  // Phones keep Save behind the "Review plan" footer.
  const review = page.getByRole("button", { name: /Review plan/ });
  if (await review.isVisible()) await review.click();
  await expect(page.getByText(/this draft stays on this device/).filter({ visible: true }).first()).toBeVisible();
  await page.locator("button:visible", { hasText: "Save draft" }).first().click();
  await expect(page).toHaveURL(/\/login\?next=.*plan=1/);
  await page.goto("/plans/new");
  await expect(page.getByText("Drive to Austin").first()).toBeVisible();
  await expect(page.getByText("Drive home to Dallas").first()).toBeVisible();
  await expect(page.getByText(picked).first()).toBeVisible();
});

test("Leave at and Home by shape the drive: the plan leaves then and is home in time", async ({ page }, info) => {
  await page.goto("/trips?days=3&people=2&mode=drive&to=austin");
  const plan = page.getByRole("region", { name: "Suggested plan" });
  await expect(plan.getByText(/^Leave 8 am /)).toBeVisible({ timeout: 45_000 });

  // The two times are part of the search: typing them offers Search again, and the plan follows.
  await page.getByLabel("Leave at", { exact: true }).fill("06:30");
  await page.getByLabel("Home by", { exact: true }).fill("15:00");
  await page.getByRole("button", { name: "Search again" }).click();
  await expect(page).toHaveURL(/leave=06%3A30.*back=15%3A00/);
  await expect(plan.getByText(/^Leave 6:30 am .+, arrive about .+ · head home .+, back about \d+(:\d\d)? (am|pm)$/)).toBeVisible({ timeout: 45_000 });
  await expect(line(page, "d1-out")).toContainText(/6:30 am to \d+(:\d\d)? am · Drive to Austin/);
  // Home by 3 pm: the journey line's "back about" time is no later than that, or the plan says why it can't be.
  const journey = await plan.getByText(/^Leave 6:30 am /).innerText();
  const [, h, m = "0", half] = /back about (\d+)(?::(\d\d))? (am|pm)$/.exec(journey)!;
  const minutes = ((Number(h) % 12) + (half === "pm" ? 12 : 0)) * 60 + Number(m);
  expect(minutes <= 15 * 60 || (await plan.getByText(/after the 3:00 pm you asked for/).count()) > 0).toBe(true);
  await page.evaluate(() => window.scrollTo(0, 0));
  await shot(page, "trips-times", info.project.name);
  await noHorizontalOverflow(page);
});

test("Typing a time or a date moves through its parts and is never wiped mid-way", async ({ page }, info) => {
  await page.goto("/trips?days=3&people=2&mode=drive&leave=06:30");
  const leave = page.getByLabel("Leave at", { exact: true });
  await expect(leave).toHaveValue("06:30");

  // Hour "1" then "0": after the "1" the time is 1:30 am, outside the allowed range, and the box must keep going.
  await leave.focus();
  await page.keyboard.type("1");
  await expect(leave).toHaveValue("01:30");
  await page.keyboard.type("0");
  await page.keyboard.type("45");
  await page.keyboard.type("a");
  await expect(leave).toHaveValue("10:45");

  // Dates the same way: month, day, year in one go, then a return date typed after it.
  const year = new Date().getFullYear() + 1;
  const start = page.getByLabel("Leaving", { exact: true });
  await start.focus();
  await page.keyboard.type(`0310${year}`);
  await expect(start).toHaveValue(`${year}-03-10`);
  const end = page.getByLabel("Returning", { exact: true });
  await end.focus();
  await page.keyboard.type(`0314${year}`);
  await expect(end).toHaveValue(`${year}-03-14`);
  await expect(page.getByLabel("Days", { exact: true })).toHaveValue("5");

  await page.getByRole("button", { name: "Search again" }).click();
  await expect(page).toHaveURL(new RegExp(`days=5.*start=${year}-03-10.*leave=10%3A45`));
  await leave.focus();
  await shot(page, "trips-typing", info.project.name);
});
