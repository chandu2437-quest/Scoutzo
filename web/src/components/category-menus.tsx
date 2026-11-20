import { connection } from "next/server";
import { browseHref } from "@/app/browse/filters";
import { getContentKinds, getVocabularyTerms } from "@/lib/api/catalog";
import { languages } from "@/lib/languages";
import { NavDropdown, type NavDropdownItem } from "./nav-dropdown";

/** The movie filter dropdowns on /movies: Genre (from the API), Language, Type and Year. Each opens /browse. */
export async function CategoryMenus() {
  // Request time only: builds must not need the API, and the year list depends on today's date.
  await connection();
  const [genres, kinds] = await Promise.all([
    getVocabularyTerms("genre").catch(() => []),
    getContentKinds().catch(() => []),
  ]);
  const year = new Date().getFullYear();

  const genreItems: NavDropdownItem[] = genres.map((g) => ({ label: g.displayName, href: browseHref({ genre: g.code }) }));
  const languageItems: NavDropdownItem[] = Object.entries(languages).map(([code, name]) => ({
    label: name,
    href: browseHref({ language: code }),
  }));
  const typeItems: NavDropdownItem[] = kinds.map((k) => ({ label: k.displayName, href: browseHref({ kind: k.code }) }));
  const yearItems: NavDropdownItem[] = [
    { label: "This year", href: browseHref({ yearFrom: year, yearTo: year }) },
    { label: "Last year", href: browseHref({ yearFrom: year - 1, yearTo: year - 1 }) },
    { label: "2020s", href: browseHref({ yearFrom: 2020, yearTo: 2029 }) },
    { label: "2010s", href: browseHref({ yearFrom: 2010, yearTo: 2019 }) },
    { label: "2000s", href: browseHref({ yearFrom: 2000, yearTo: 2009 }) },
    { label: "Before 2000", href: browseHref({ yearTo: 1999 }) },
  ];

  return (
    <>
      {genreItems.length > 0 && <NavDropdown label="Genre" items={genreItems} columns={3} />}
      <NavDropdown label="Language" items={languageItems} />
      {typeItems.length > 0 && <NavDropdown label="Type" items={typeItems} />}
      <NavDropdown label="Year" items={yearItems} />
    </>
  );
}

/** Same footprint while the menus load, so the header doesn't jump. */
export function CategoryMenusFallback() {
  return (
    <>
      {["Genre", "Language", "Type", "Year"].map((label) => (
        <span key={label} className="px-3 py-1.5 text-sm text-muted/60">
          {label}
        </span>
      ))}
    </>
  );
}
