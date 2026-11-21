/**
 * Password rules, matching the API (ASP.NET Identity: RequiredLength 8, RequireUppercase, RequireDigit,
 * RequireNonAlphanumeric). "Special character" is anything that isn't a letter or digit, as Identity counts it.
 */

export const passwordMinLength = 8;

export type PasswordRule = { id: string; label: string; missing: string; test: (password: string) => boolean };

export const passwordRules: PasswordRule[] = [
  { id: "length", label: `${passwordMinLength}+ characters`, missing: `at least ${passwordMinLength} characters`, test: (p) => p.length >= passwordMinLength },
  { id: "upper", label: "An uppercase letter", missing: "an uppercase letter", test: (p) => /\p{Lu}/u.test(p) },
  { id: "number", label: "A number", missing: "a number", test: (p) => /\p{Nd}/u.test(p) },
  { id: "special", label: "A special character (! @ # ?)", missing: "a special character", test: (p) => /[^\p{L}\p{N}]/u.test(p) },
];

/** What's still missing, in plain words (empty when the password meets every rule). */
export function missingPasswordRules(password: string): string[] {
  return passwordRules.filter((r) => !r.test(password)).map((r) => r.missing);
}

/** "a, b and c" */
export function joinList(items: string[]): string {
  return items.length <= 1 ? (items[0] ?? "") : `${items.slice(0, -1).join(", ")} and ${items.at(-1)}`;
}

export type Strength = { score: 0 | 1 | 2 | 3 | 4; label: "Too weak" | "Fair" | "Good" | "Strong" | "" };

const common = /password|passw0rd|123456|qwerty|letmein|welcome|admin|iloveyou|scoutzo/i;

/**
 * A simple, explainable strength estimate. Below the rules it's always "Too weak"; past them, length and variety raise it,
 * and well-known passwords or words never rise above "Fair".
 */
export function passwordStrength(password: string): Strength {
  if (!password) return { score: 0, label: "" };
  if (missingPasswordRules(password).length > 0) return { score: 1, label: "Too weak" };
  const variety = [/\p{Ll}/u, /\p{Lu}/u, /\p{Nd}/u, /[^\p{L}\p{N}]/u].filter((r) => r.test(password)).length;
  if (common.test(password)) return { score: 2, label: "Fair" };
  if (password.length >= 14 && variety === 4) return { score: 4, label: "Strong" };
  if (password.length >= 11 || (password.length >= 10 && variety === 4)) return { score: 3, label: "Good" };
  return { score: 2, label: "Fair" };
}
