import Link from "next/link";
import { CalendarIcon, CompassIcon, UtensilsIcon } from "./icons";
import { OccasionIcon } from "./occasion-icon";

const actions = [
  { href: "/restaurants", label: "Find food", short: "Eat", hint: "Restaurants near you", Icon: UtensilsIcon },
  { href: "/activities", label: "Something to do", short: "Explore", hint: "Parks, games, music…", Icon: CompassIcon },
  { href: "/movies", label: "What to watch", short: "Watch", hint: "Theatres and OTT", Icon: ({ className }: { className?: string }) => <OccasionIcon code="movie-night" className={className} /> },
  { href: "/plans", label: "Plan a day out", short: "Plan", hint: "Build a timed plan", Icon: CalendarIcon },
];

/** Four big shortcuts to the main things people come for. */
export function QuickActions() {
  return (
    <nav aria-label="Quick actions" className="grid grid-cols-4 gap-2">
      {actions.map(({ href, label, short, hint, Icon }) => (
        <Link
          key={href}
          aria-label={label}
          href={href}
          className="group flex flex-col items-center gap-1.5 rounded-xl border border-border bg-surface p-2.5 text-center transition hover:border-accent hover:shadow-sm sm:flex-row sm:gap-3 sm:p-3 sm:text-left"
        >
          <span className="grid size-10 shrink-0 place-items-center rounded-lg bg-accent/10 text-accent">
            <Icon className="size-5" />
          </span>
          <span className="min-w-0">
            {/* One short word on phones (the tiles are narrow), the full label from sm up. */}
            <span className="block whitespace-nowrap text-xs font-semibold group-hover:text-accent sm:hidden">{short}</span>
            <span className="hidden truncate text-sm font-semibold group-hover:text-accent sm:block">{label}</span>
            <span className="hidden truncate text-xs text-muted sm:block">{hint}</span>
          </span>
        </Link>
      ))}
    </nav>
  );
}
