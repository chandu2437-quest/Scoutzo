"use client";

import { useEffect, useState } from "react";

type Theme = "system" | "light" | "dark";
const key = "scoutzo-theme";

const options: { value: Theme; label: string; icon: string }[] = [
  { value: "light", label: "Light", icon: "☀" },
  { value: "dark", label: "Dark", icon: "☾" },
  { value: "system", label: "System", icon: "◐" },
];

/** Sets data-theme on <html> (none = follow the OS) and remembers the choice in this browser. */
function applyTheme(value: Theme) {
  const root = document.documentElement;
  if (value === "system") root.removeAttribute("data-theme");
  else root.setAttribute("data-theme", value);
  try {
    if (value === "system") localStorage.removeItem(key);
    else localStorage.setItem(key, value);
  } catch {
    // Storage blocked: the choice still applies to this page.
  }
}

/** Light / Dark / System, kept in this browser only (localStorage) and applied as data-theme on <html>. */
export function ThemePicker() {
  const [theme, setTheme] = useState<Theme>("system");

  useEffect(() => {
    const saved = document.documentElement.getAttribute("data-theme");
    // eslint-disable-next-line react-hooks/set-state-in-effect -- read once from the DOM the head script already set
    setTheme(saved === "light" || saved === "dark" ? saved : "system");
  }, []);

  const choose = (value: Theme) => {
    setTheme(value);
    applyTheme(value);
  };

  return (
    <div className="mt-1 border-t border-border px-3 pt-2 pb-1.5">
      <p className="pb-1.5 text-xs text-muted">Theme</p>
      <div role="radiogroup" aria-label="Theme" className="grid grid-cols-3 gap-1 rounded-lg bg-surface-2 p-0.5">
        {options.map((o) => (
          <button
            key={o.value}
            type="button"
            role="radio"
            aria-checked={theme === o.value}
            onClick={() => choose(o.value)}
            className={`flex h-8 items-center justify-center gap-1 rounded-md text-xs font-medium transition ${
              theme === o.value ? "bg-surface text-fg shadow-sm" : "text-muted hover:text-fg"
            }`}
          >
            <span aria-hidden>{o.icon}</span>
            {o.label}
          </button>
        ))}
      </div>
    </div>
  );
}
