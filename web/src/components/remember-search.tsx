"use client";

import { useEffect } from "react";
import { rememberSearch, type RecentSearchKind } from "@/app/actions/searches";

/** Remembers that a signed-in visitor opened something (once per page view). Renders nothing. */
export function RememberSearch({ kind, value, label }: { kind: RecentSearchKind; value: string; label?: string }) {
  useEffect(() => {
    void rememberSearch(kind, value, label);
  }, [kind, value, label]);
  return null;
}
