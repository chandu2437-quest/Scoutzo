"use client";

import Form from "next/form";
import { rememberSearch } from "@/app/actions/searches";
import { SearchIcon } from "./icons";

/**
 * The header search box. Submits to /browse?q=… (client-side navigation via next/form). A signed-in visitor's search is
 * also remembered (best effort, in the background); signed out, the API ignores it.
 */
export function HeaderSearch() {
  return (
    <Form
      action="/browse"
      role="search"
      onSubmit={(e) => {
        const q = new FormData(e.currentTarget).get("q");
        if (typeof q === "string" && q.trim()) void rememberSearch("movie", q);
      }}
      className="relative min-w-0 flex-1 md:w-56 md:flex-none md:transition-[width] md:focus-within:w-80 lg:w-64"
    >
      <SearchIcon className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted" />
      <input
        name="q"
        type="search"
        placeholder="Search titles…"
        aria-label="Search movies and series"
        className="h-9 w-full rounded-full border border-border bg-surface pr-4 pl-9 text-sm outline-none placeholder:text-muted focus:border-accent"
      />
    </Form>
  );
}
