#!/usr/bin/env node
// Card photos from Unsplash (free for commercial use; https://unsplash.com/license), via the official API.
//
//   node scripts/photos/fetch-photos.mjs search [key,key...]   # candidates + a contact sheet to review
//   node scripts/photos/fetch-photos.mjs apply                 # records the picks in choices.json
//
// Unsplash API guidelines (https://help.unsplash.com/en/articles/2511245-unsplash-api-guidelines) are followed:
// - images are hotlinked from images.unsplash.com (never re-hosted); the web app's image loader sizes them;
// - picking a photo calls its download_location endpoint;
// - every photo credits the photographer and Unsplash, with utm_source/utm_medium links (see web/src/lib/photos.ts).
// Unsplash+ (paid) photos are skipped.
//
// The access key comes from UNSPLASH_ACCESS_KEY or the API project's user-secrets ("Unsplash:AccessKey");
// it is never printed or committed. The picks and credits are written to web/src/lib/photo-credits.json.

import { execFileSync } from "node:child_process";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, "..", "..");
const queriesFile = join(here, "queries.json");
const candidatesFile = join(here, ".review", "candidates.json");
const sheetFile = join(here, ".review", "contact-sheet.html");
const choicesFile = join(here, "choices.json");
const creditsFile = join(root, "web", "src", "lib", "photo-credits.json");

function accessKey() {
  if (process.env.UNSPLASH_ACCESS_KEY) return process.env.UNSPLASH_ACCESS_KEY.trim();
  try {
    const out = execFileSync("dotnet", ["user-secrets", "list", "--project", join(root, "src", "Host", "BingeRadar.Api")], { encoding: "utf8" });
    const line = out.split("\n").find((l) => l.startsWith("Unsplash:AccessKey = "));
    if (line) return line.slice("Unsplash:AccessKey = ".length).trim();
  } catch {
    // fall through
  }
  console.error('No Unsplash key. Set UNSPLASH_ACCESS_KEY, or: dotnet user-secrets set "Unsplash:AccessKey" "<key>" --project src/Host/BingeRadar.Api');
  process.exit(1);
}

async function unsplash(pathOrUrl, key) {
  const url = pathOrUrl.startsWith("https://") ? pathOrUrl : `https://api.unsplash.com/${pathOrUrl}`;
  const response = await fetch(url, { headers: { Authorization: `Client-ID ${key}`, "Accept-Version": "v1" } });
  if (!response.ok) throw new Error(`Unsplash ${response.status} for ${url.split("?")[0]}`);
  return response.json();
}

function readJson(file, fallback) {
  return existsSync(file) ? JSON.parse(readFileSync(file, "utf8")) : fallback;
}

async function search(onlyKeys) {
  const key = accessKey();
  const queries = Object.entries(readJson(queriesFile, {})).filter(([k]) => !k.startsWith("_") && (!onlyKeys || onlyKeys.includes(k)));
  const candidates = readJson(candidatesFile, {});
  for (const [cardKey, query] of queries) {
    const result = await unsplash(`search/photos?query=${encodeURIComponent(query)}&orientation=landscape&content_filter=high&per_page=8`, key);
    candidates[cardKey] = result.results
      .filter((p) => !p.premium && !p.plus)
      .slice(0, 6)
      .map((p) => ({
        id: p.id,
        raw: p.urls.raw,
        preview: p.urls.small,
        pageUrl: p.links.html,
        downloadLocation: p.links.download_location,
        photographer: p.user.name,
        photographerUrl: p.user.links.html,
        alt: p.alt_description ?? p.description ?? "",
      }));
    console.log(`${cardKey}: ${candidates[cardKey].length} candidates`);
  }
  mkdirSync(dirname(candidatesFile), { recursive: true });
  writeFileSync(candidatesFile, JSON.stringify(candidates, null, 2));

  const esc = (s) => String(s ?? "").replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
  const rows = Object.entries(candidates)
    .map(
      ([cardKey, list]) =>
        `<section><h2>${esc(cardKey)}</h2><div>${list
          .map((p, i) => `<figure><img src="${esc(p.preview)}" alt=""><figcaption>${i}: ${esc(p.alt).slice(0, 60)}</figcaption></figure>`)
          .join("")}</div></section>`,
    )
    .join("");
  writeFileSync(
    sheetFile,
    `<!doctype html><meta charset="utf-8"><style>body{font:12px system-ui;margin:8px;background:#fff}h2{font-size:13px;margin:8px 0 4px}div{display:flex;gap:6px}figure{margin:0;width:200px}img{width:200px;height:125px;object-fit:cover;display:block}figcaption{height:28px;overflow:hidden}</style>${rows}`,
  );
  console.log(`Review ${sheetFile}, then put { "<card key>": <candidate index> } in ${choicesFile} and run apply.`);
}

/** Experience ids by slug, from the running API, so the UI can find a photo from a saved item's id too. */
async function experienceIds() {
  const base = process.env.BINGERADAR_API_URL ?? "http://localhost:5080";
  const response = await fetch(`${base}/api/experiences?pageSize=100`);
  if (!response.ok) throw new Error(`API ${response.status}: start the API (dotnet run --project src/Host/BingeRadar.Api) first.`);
  return Object.fromEntries((await response.json()).items.map((e) => [e.slug, e.id]));
}

/**
 * Records the picks with their credits (no API calls), then sends each picked photo's download ping, as the API
 * guidelines require. Pings are saved as they succeed; when the hourly limit is reached, run apply again later.
 */
async function apply() {
  const ids = await experienceIds();
  const candidates = readJson(candidatesFile, {});
  const choices = readJson(choicesFile, {});
  const credits = readJson(creditsFile, {});
  const save = () => writeFileSync(creditsFile, JSON.stringify(Object.fromEntries(Object.entries(credits).sort()), null, 2) + "\n");

  for (const [cardKey, index] of Object.entries(choices)) {
    if (cardKey.startsWith("_")) continue;
    const photo = candidates[cardKey]?.[index];
    if (!photo) throw new Error(`No candidate ${index} for ${cardKey}; run search first.`);
    if (credits[cardKey]?.unsplashId === photo.id) continue; // unchanged pick
    const kind = cardKey.split(":")[0];
    const name = cardKey.slice(kind.length + 1);
    credits[cardKey] = {
      ...(kind === "experience" ? { id: ids[name] ?? null } : {}),
      unsplashId: photo.id,
      src: photo.raw,
      alt: photo.alt,
      photographer: photo.photographer,
      photographerUrl: photo.photographerUrl,
      pageUrl: photo.pageUrl,
      provider: "Unsplash",
      downloadLocation: photo.downloadLocation,
      downloadTracked: false,
    };
  }
  save();

  const pending = Object.entries(credits).filter(([, c]) => c.provider === "Unsplash" && !c.downloadTracked);
  if (pending.length === 0) return console.log(`All ${Object.keys(credits).length} photos recorded and tracked.`);
  const key = accessKey();
  let sent = 0;
  for (const [cardKey, credit] of pending) {
    try {
      await unsplash(credit.downloadLocation, key);
    } catch (error) {
      save();
      console.log(`Tracked ${sent} now; ${pending.length - sent} still to send (${error.message}). Run apply again in an hour.`);
      return;
    }
    credit.downloadTracked = true;
    sent++;
    save();
    console.log(`${cardKey}: tracked`);
  }
  console.log(`All ${Object.keys(credits).length} photos recorded and tracked.`);
}

const [command, only] = process.argv.slice(2);
if (command === "search") await search(only?.split(","));
else if (command === "apply") await apply();
else console.log("Usage: node scripts/photos/fetch-photos.mjs search [key,key] | apply");
