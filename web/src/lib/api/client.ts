import "server-only";

import type { components } from "./schema";

/** Generated from the API's OpenAPI document. Regenerate with `npm run gen:api` while the API is running. */
export type Schemas = components["schemas"];

export type ValidationProblem = Schemas["HttpValidationProblemDetails"];

/** Thrown for any non-2xx response except 404, which the helpers turn into `null`. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: ValidationProblem | undefined,
    path: string,
  ) {
    super(`Scoutzo API ${status} for ${path}${problem?.title ? `: ${problem.title}` : ""}`);
    this.name = "ApiError";
  }
}

const baseUrl = process.env.SCOUTZO_API_URL ?? "http://localhost:5080";

export type Query = Record<string, string | number | undefined | null>;

/** GET a JSON resource. Returns `null` on 404 so pages can call `notFound()`. */
export async function apiGet<T>(path: string, query?: Query): Promise<T | null> {
  const url = new URL(path, baseUrl);
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== null && value !== "") {
      url.searchParams.set(key, String(value));
    }
  }

  const response = await fetch(url, { headers: { Accept: "application/json" } });
  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    const problem = response.headers.get("content-type")?.includes("json")
      ? ((await response.json()) as ValidationProblem)
      : undefined;
    throw new ApiError(response.status, problem, url.pathname + url.search);
  }

  return (await response.json()) as T;
}

/**
 * POST JSON without the viewer's session (non-personal requests that can be cached, e.g. what's showing in a city). Sends
 * the CSRF header every state-changing route requires. Returns `null` on 404.
 */
export async function apiPost<T>(path: string, body: unknown): Promise<T | null> {
  const url = new URL(path, baseUrl);
  const response = await fetch(url, {
    method: "POST",
    headers: { Accept: "application/json", "Content-Type": "application/json", "X-Scoutzo-Csrf": "1" },
    body: JSON.stringify(body),
  });
  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    const problem = response.headers.get("content-type")?.includes("json")
      ? ((await response.json()) as ValidationProblem)
      : undefined;
    throw new ApiError(response.status, problem, url.pathname);
  }

  return (await response.json()) as T;
}
