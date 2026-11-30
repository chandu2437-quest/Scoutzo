import AxeBuilder from "@axe-core/playwright";
import { expect, test, type Page } from "@playwright/test";

/**
 * Spec V3 P0 slice 2 (flag V3.Trips, on in development): acceptance tests D (budget slider) and E (blank or given
 * destination) against the running app. Destinations come from our own catalogue; places in a destination from the
 * places provider. Screenshots: docs/screenshots/v3/<name>-<desktop|mobile>.png.
 */
const dallas = { country: "US", region: "TX", regionName: "Texas", city: "Dallas", language: "en", source: "manual" };
const hyderabad = { country: "IN", region: "TG", regionName: "Telangana", city: "Hyderabad", language: "te", source: "manual" };

async function locate(page: Page, baseURL: string | undefined, location: object, zone: string) {
  const url = baseURL ?? "http://localhost:3000";
  await page.context().addCookies([
    { name: "scoutzo-location", value: encodeURIComponent(JSON.stringify(location)), url },
    { name: "scoutzo-tz", value: encodeURIComponent(zone), url },
  ]);
}

test.beforeEach(async ({ page, baseURL }) => locate(page, baseURL, dallas, "America/Chicago"));

const shot = (page: Page, name: string, project: string) =>
  page.screenshot({ path: `../docs/screenshots/v3/${name}-${project}.png`, fullPage: false });

async function noHorizontalOverflow(page: Page) {
  const [scroll, width] = await page.evaluate(() => [document.documentElement.scrollWidth, window.innerWidth]);
  expect(scroll, "page scrolls sideways").toBeLessThanOrEqual(width);
}

const amount = (page: Page) => page.getByRole("textbox", { name: /budget/i });
const results = (page: Page) => page.getByRole("heading", { name: /\d+ places? from/ });

test("D: the budget works by keyboard, by typing and per person, in USD and INR; the newest search wins", async ({ page, baseURL }, info) => {
  await page.goto("/trips");
  await expect(results(page)).toContainText("from Dallas");
  await expect(amount(page)).toHaveValue("$1,500");
  await expect(page.getByText("$750 per person")).toBeVisible();

  // Keyboard: one arrow step on the slider is one step of the budget, and it searches.
  const slider = page.getByRole("slider", { name: "Group budget" });
  await slider.focus();
  await page.keyboard.press("ArrowRight");
  await expect(amount(page)).toHaveValue("$1,600");
  await expect(page).toHaveURL(/budget=1600/);
  await expect(slider).toHaveAttribute("aria-valuetext", "$1,600 for the group, $800 per person");

  // Per person shows the same money another way: the group total doesn't change.
  await page.getByRole("radio", { name: "Per person" }).click();
  await expect(amount(page)).toHaveValue("$800");
  await expect(page.getByText("$1,600 for the group")).toBeVisible();
  await expect(page).toHaveURL(/budget=1600.*per=person/);

  // Typing: per person, beyond the slider's range.
  await amount(page).fill("9000");
  await amount(page).press("Enter");
  await expect(amount(page)).toHaveValue("$9,000");
  await expect(page.getByText("$18,000 for the group")).toBeVisible();
  await expect(page.getByText("$10,000+")).toBeVisible();
  await expect(page).toHaveURL(/budget=18000/);

  // Something that isn't an amount is refused in words and changes nothing.
  await amount(page).fill("lots");
  await expect(page.getByText("Enter an amount, such as 1500.")).toBeVisible();
  await amount(page).press("Enter");
  await expect(amount(page)).toHaveValue("$9,000");

  // Quick changes in a row: what is shown is the answer to the last one.
  const days = page.getByLabel("Days", { exact: true });
  await days.selectOption("2");
  await days.selectOption("6");
  await days.selectOption("4");
  await expect(page.getByText(/^4 days · 2 people · Any · \$18,000$/)).toBeVisible();
  await expect(page.locator("[aria-busy=false]")).toBeVisible();
  await expect(page.getByText("Suits 3 nights").first()).toBeVisible();

  // Costs: an estimate where there is one, the rest named, never a zero.
  await expect(page.getByText(/Not priced yet: .*stay, food, activities/).first()).toBeVisible();
  await expect(page.getByText(/\$0\b/)).toHaveCount(0);
  await shot(page, "trips", info.project.name);
  await noHorizontalOverflow(page);

  // India: rupees, its own range, no conversion.
  await locate(page, baseURL, hyderabad, "Asia/Kolkata");
  await page.goto("/trips");
  await expect(results(page)).toContainText("from Hyderabad");
  await expect(amount(page)).toHaveValue("₹30,000");
  await expect(page.getByText("₹15,000 per person")).toBeVisible();
  await expect(page.getByText("₹2,50,000")).toBeVisible();
  await shot(page, "trips-india", info.project.name);
  await noHorizontalOverflow(page);
});

test("E: a blank destination lists several places; choosing one shows its outline and places, and Back returns", async ({ page }, info) => {
  await page.goto("/trips?days=4&people=4&mode=drive");
  await expect(results(page)).toBeVisible();
  const cards = page.getByRole("button", { name: /^View trip to / });
  expect(await cards.count()).toBeGreaterThanOrEqual(3);
  await expect(page.getByLabel("To", { exact: true })).toHaveValue("");
  await expect(page.getByText(/^About .* drive each way$/).first()).toBeVisible();

  await page.getByRole("button", { name: "View trip to Austin" }).click();
  await expect(page).toHaveURL(/to=austin/);
  await expect(page.getByRole("heading", { name: "Austin", level: 2 })).toBeVisible();
  await expect(page.getByLabel("To", { exact: true })).toHaveValue("austin");
  await expect(page.getByRole("heading", { name: "Trip outline" })).toBeVisible();
  await expect(page.getByText("Day 4")).toBeVisible();
  await expect(page.getByText(/Travel to Austin: about .* drive each way/)).toBeVisible();
  await expect(page.getByText("Travel home")).toBeVisible();

  // Local inventory: real places in Austin from the places provider (or an honest message when it has none).
  const panel = page.getByRole("tabpanel", { name: "Things to do" });
  await expect(panel.getByRole("listitem").first().or(panel.getByText(/aren't available|couldn't be loaded|Nothing found/))).toBeVisible();
  await expect(page.getByRole("heading", { name: "More destinations" })).toBeVisible();
  await shot(page, "trips-destination", info.project.name);
  await noHorizontalOverflow(page);

  await page.getByRole("tab", { name: "Food" }).click();
  await expect(page.getByRole("tabpanel", { name: "Food" })).toBeVisible();

  // Back returns to the list with the same preferences.
  await page.goBack();
  await expect(page).not.toHaveURL(/to=/);
  await expect(results(page)).toBeVisible();
  await expect(page.getByLabel("Days", { exact: true })).toHaveValue("4");
  await expect(page.getByLabel("People", { exact: true })).toHaveValue("4");

  // A far destination is offered by air without an invented time or fare.
  await page.getByLabel("How you travel").getByRole("radio", { name: "Any" }).click();
  await page.getByLabel("To", { exact: true }).selectOption("new-york-city");
  await expect(page.getByRole("heading", { name: "New York City", level: 2 })).toBeVisible();
  await expect(page.getByLabel("Getting there and costs").getByText("Flight times and fares aren't available yet")).toBeVisible();
  await expect(page.getByRole("link", { name: /Check flights on Google Flights/ })).toHaveAttribute("href", /google\.com\/travel\/flights/);
  await expect(page.getByLabel("Getting there and costs").getByText(/Not priced yet: airfare, stay, food, activities/)).toBeVisible();
});

test("Flying: the destination names the airport to fly into, with no invented times or fares", async ({ page }, info) => {
  await page.goto("/trips?days=4&people=2&mode=fly&to=new-orleans");
  const getting = page.getByRole("complementary", { name: "Getting there and costs" });
  await expect(getting).toContainText("Flight times and fares aren't available yet");
  await expect(getting).toContainText("Fly into Louis Armstrong New Orleans International Airport (MSY), about 12 mi from New Orleans in a straight line.");
  await expect(getting.getByRole("link", { name: /Check flights/ })).toHaveAttribute("href", /to%20MSY$/);
  await expect(page.getByRole("list", { name: "Why it fits" }).first()).toContainText("Fly into MSY");
  await noHorizontalOverflow(page);
  await shot(page, "trips-fly", info.project.name);
});

test("Nothing fits: one-tap ways to widen, nothing relaxed silently", async ({ page }) => {
  await page.goto("/trips?days=1&mode=drive&styles=beach");
  await expect(page.getByText("Nothing fits all of that. Widen one thing:")).toBeVisible();
  await expect(page.getByRole("button", { name: /^View trip to / })).toHaveCount(0);
  await page.getByRole("button", { name: "Any kind of trip" }).click();
  await expect(results(page)).toBeVisible();
  await expect(page.getByRole("button", { name: "Anything" })).toHaveAttribute("aria-pressed", "true");
});

test("Trips are reachable from Home, the vacation occasion and the header search", async ({ page }) => {
  await page.goto("/");
  await page.getByRole("navigation", { name: "Categories" }).getByRole("link", { name: "Trips" }).click();
  await expect(page).toHaveURL(/\/trips$/);
  await expect(page.getByRole("heading", { name: "Where to next?" })).toBeVisible();

  await page.goto("/discover/vacation");
  await expect(page).toHaveURL(/\/trips$/);

  const search = page.getByRole("combobox", { name: /search/i });
  const menu = page.getByRole("listbox", { name: "Search in" });
  // Typed again until the menu answers: text typed before the header has hydrated opens nothing.
  await expect(async () => {
    await search.fill("");
    await search.fill("trip to new orleans");
    await expect(menu.getByRole("option").first()).toContainText("Trips", { timeout: 2000 });
  }).toPass({ timeout: 20000 });
  // Clicked rather than Enter: the pointer may rest on another option, and hovering an option selects it.
  await menu.getByRole("option", { name: /Trips/ }).click();
  await expect(page).toHaveURL(/\/trips\?to=new-orleans/);
  await expect(page.getByRole("heading", { name: "New Orleans", level: 2 })).toBeVisible();
});

test("J: the trips page has no serious accessibility violations", async ({ page }) => {
  await page.goto("/trips");
  await expect(results(page)).toBeVisible();
  const list = await new AxeBuilder({ page: page as never }).withTags(["wcag2a", "wcag2aa", "wcag22aa"]).analyze();
  const serious = list.violations.filter((v) => v.impact === "serious" || v.impact === "critical");
  expect(serious.map((v) => `${v.id}: ${v.nodes[0]?.html.slice(0, 120)}`)).toEqual([]);

  await page.getByRole("button", { name: /^View trip to / }).first().click();
  await expect(page.getByRole("heading", { name: "Trip outline" })).toBeVisible();
  const panel = page.getByRole("tabpanel", { name: "Things to do" });
  await expect(panel.getByRole("listitem").first().or(panel.getByText(/aren't available|couldn't be loaded|Nothing found/))).toBeVisible();
  // Back to the top first: controls scrolled under the sticky header would count as too small to tap.
  await page.evaluate(() => window.scrollTo(0, 0));
  // The place cards are part of the check: each is one button (its name) with separate Maps / Website links.
  const detail = await new AxeBuilder({ page: page as never }).withTags(["wcag2a", "wcag2aa", "wcag22aa"]).analyze();
  const seriousDetail = detail.violations.filter((v) => v.impact === "serious" || v.impact === "critical");
  expect(seriousDetail.map((v) => `${v.id}: ${v.nodes[0]?.html.slice(0, 120)} @ ${v.nodes[0]?.target.join(" ")}`)).toEqual([]);
});
