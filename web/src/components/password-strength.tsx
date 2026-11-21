import { passwordRules, passwordStrength } from "@/lib/password-rules";

const barColour = ["bg-border", "bg-danger", "bg-amber-500", "bg-emerald-500", "bg-emerald-600"] as const;
const textColour = ["text-muted", "text-danger", "text-amber-600", "text-emerald-600", "text-emerald-600"] as const;

/** A four-step strength bar and a live checklist of the password rules. Announced politely to screen readers. */
export function PasswordStrength({ password, id }: { password: string; id?: string }) {
  const { score, label } = passwordStrength(password);

  return (
    <div id={id} className="space-y-2">
      <div className="flex items-center gap-3">
        <div className="grid flex-1 grid-cols-4 gap-1" aria-hidden>
          {[1, 2, 3, 4].map((step) => (
            <span key={step} className={`h-1.5 rounded-full transition-colors ${score >= step ? barColour[score] : "bg-border"}`} />
          ))}
        </div>
        <span className={`w-16 text-right text-xs font-medium ${textColour[score]}`} aria-live="polite">
          {label}
        </span>
      </div>
      <ul className="grid grid-cols-1 gap-x-4 gap-y-1 text-xs sm:grid-cols-2" aria-label="Password requirements">
        {passwordRules.map((rule) => {
          const met = rule.test(password);
          return (
            <li key={rule.id} className={`flex items-center gap-1.5 ${met ? "text-emerald-600" : "text-muted"}`}>
              <span aria-hidden className="w-3 text-center">
                {met ? "✓" : "•"}
              </span>
              {rule.label}
              <span className="sr-only">{met ? " (done)" : " (needed)"}</span>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
