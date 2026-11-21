"use client";

import { usePathname } from "next/navigation";

/** Renders its children except on the given paths (e.g. hides the "confirm your email" banner on the page that confirms it). */
export function HideOnPaths({ paths, children }: { paths: string[]; children: React.ReactNode }) {
  return paths.includes(usePathname()) ? null : children;
}
