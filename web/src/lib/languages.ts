/**
 * Languages BingeRadar focuses on (ISO 639-1). This mirrors the API's `Markets` configuration
 * and should come from `GET /api/markets` once that endpoint exists.
 */
export const languages: Record<string, string> = {
  en: "English",
  te: "Telugu",
  hi: "Hindi",
  ta: "Tamil",
  ml: "Malayalam",
  ko: "Korean",
};

export function languageName(code: string): string {
  return languages[code] ?? code.toUpperCase();
}
