// Display labels for experiences. Durations and cost levels on editorial ideas are typical estimates,
// never prices or hours, and the UI always says so.

type CostLevel = "free" | "low" | "medium" | "high";
type Setting = "atHome" | "out" | "either";

const costLabels: Record<CostLevel, string> = {
  free: "Free",
  low: "Low cost",
  medium: "Mid-range",
  high: "Splurge",
};

const settingLabels: Record<Setting, string> = {
  atHome: "At home",
  out: "Going out",
  either: "Home or out",
};

export function costLabel(level: CostLevel | null | undefined): string | null {
  return level ? costLabels[level] : null;
}

export function settingLabel(setting: Setting): string {
  return settingLabels[setting];
}

/** "About 2 h", "About 90 min". */
export function durationLabel(minutes: number | null | undefined): string | null {
  if (!minutes) return null;
  if (minutes < 90) return `About ${minutes} min`;
  const hours = Math.round(minutes / 30) / 2;
  return `About ${hours % 1 === 0 ? hours : hours.toFixed(1)} h`;
}

/** Soft colour wash per leading category; translucent so it works in light and dark themes. */
const categoryWash: Record<string, string> = {
  food: "from-orange-500/25",
  snacks: "from-yellow-500/25",
  movies: "from-indigo-500/25",
  outdoors: "from-emerald-500/25",
  active: "from-lime-500/25",
  culture: "from-purple-500/25",
  music: "from-pink-500/25",
  games: "from-sky-500/25",
  creative: "from-fuchsia-500/25",
  wellness: "from-teal-500/25",
  learning: "from-blue-500/25",
  nightlife: "from-violet-500/25",
  social: "from-amber-500/25",
  travel: "from-cyan-500/25",
};

export function categoryWashClass(categories: readonly string[]): string {
  return categoryWash[categories[0] ?? ""] ?? "from-accent/20";
}
