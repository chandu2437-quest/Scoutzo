/** Provider mark. Logos arrive with real provider data (layer 3); until then, a monogram. */
export function ProviderBadge({ id, name }: { id: string; name: string }) {
  let hash = 0;
  for (const c of id) hash = (hash * 31 + c.charCodeAt(0)) | 0;
  const hue = Math.abs(hash) % 360;
  const initials = name
    .split(/\s+/)
    .map((w) => w[0])
    .join("")
    .slice(0, 2)
    .toUpperCase();
  return (
    <span
      aria-hidden
      className="grid size-9 shrink-0 place-items-center rounded-lg text-xs font-bold text-white"
      style={{ background: `hsl(${hue} 55% 38%)` }}
    >
      {initials}
    </span>
  );
}
