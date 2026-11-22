import "server-only";

import { cookies } from "next/headers";
import { cache } from "react";
import { ApiError, type Schemas, type ValidationProblem } from "./client";

/**
 * Calls to the API on behalf of the signed-in visitor.
 *
 * The browser only ever talks to this Next.js app. The API's HTTP-only auth cookie is kept on this site and
 * forwarded server-side, together with the CSRF header the API requires for changes. Nothing here is
 * cached across requests: it is personal data.
 */

export const authCookie = "scoutzo.auth";
const baseUrl = process.env.SCOUTZO_API_URL ?? "http://localhost:5080";

export type Me = Schemas["MeResponse"];

export type ApiResult<T> = { ok: true; status: number; data: T } | { ok: false; status: number; problem?: ValidationProblem };

/** Sends a request with the visitor's auth cookie. Never throws for HTTP errors; network errors still throw. */
export async function sessionFetch<T>(path: string, init: { method?: string; body?: unknown; headers?: Record<string, string> } = {}): Promise<ApiResult<T>> {
  const store = await cookies();
  const token = store.get(authCookie)?.value;
  const method = init.method ?? "GET";
  const response = await fetch(new URL(path, baseUrl), {
    method,
    cache: "no-store",
    headers: {
      Accept: "application/json",
      ...(init.body !== undefined ? { "Content-Type": "application/json" } : {}),
      ...(token ? { Cookie: `${authCookie}=${token}` } : {}),
      ...(method !== "GET" ? { "X-Scoutzo-Csrf": "1" } : {}),
      ...init.headers,
    },
    body: init.body !== undefined ? JSON.stringify(init.body) : undefined,
  });

  await keepRenewedCookie(response);

  const json = response.status !== 204 && response.headers.get("content-type")?.includes("json") ? await response.json() : undefined;
  return response.ok
    ? { ok: true, status: response.status, data: json as T }
    : { ok: false, status: response.status, problem: json as ValidationProblem | undefined };
}

/** Like sessionFetch but throws ApiError on failure (for reads where an error page is the right answer). */
export async function sessionGet<T>(path: string): Promise<T> {
  const result = await sessionFetch<T>(path);
  if (!result.ok) throw new ApiError(result.status, result.problem, path);
  return result.data;
}

/** The signed-in visitor, or null. Cached for the duration of one request only. */
export const getCurrentUser = cache(async (): Promise<Me | null> => {
  if (!(await cookies()).get(authCookie)) return null;
  const result = await sessionFetch<Me>("/api/users/me");
  return result.ok ? result.data : null;
});

/**
 * Copies the API's auth cookie (set on sign-in, renewed by sliding expiration) onto this site.
 * Cookies can only be written in Server Actions and Route Handlers; elsewhere a renewal is skipped,
 * which is harmless because the current cookie is still valid.
 */
export async function keepRenewedCookie(response: Response) {
  const header = response.headers.getSetCookie().find((c) => c.startsWith(`${authCookie}=`));
  if (!header) return;

  const [pair, ...attributes] = header.split(";").map((p) => p.trim());
  const value = pair.slice(authCookie.length + 1);
  const expires = attributes.find((a) => a.toLowerCase().startsWith("expires="))?.slice("expires=".length);
  try {
    const store = await cookies();
    if (!value) {
      store.delete(authCookie);
      return;
    }
    store.set(authCookie, value, {
      httpOnly: true,
      sameSite: "lax",
      secure: process.env.NODE_ENV === "production",
      path: "/",
      ...(expires ? { expires: new Date(expires) } : {}),
    });
  } catch {
    // Rendering a page: cookies are read-only here.
  }
}

export type CollectionSummary = Schemas["CollectionSummary"];
export type CollectionDetails = Schemas["CollectionDetails"];
export type CollectionMembership = Schemas["CollectionMembership"];
export type SavedItem = Schemas["SavedItem"];

/** A short, human message from a failed API result. */
export function problemMessage(result: { status: number; problem?: ValidationProblem }, fallback: string): string {
  const fieldErrors = Object.values(result.problem?.errors ?? {}).flat();
  return fieldErrors[0] ?? result.problem?.detail ?? result.problem?.title ?? fallback;
}

/** A GET with the visitor's auth cookie, returning the raw response (for files such as calendar exports). */
export async function sessionRaw(path: string): Promise<Response | null> {
  const store = await cookies();
  const token = store.get(authCookie)?.value;
  const response = await fetch(new URL(path, baseUrl), {
    cache: "no-store",
    headers: token ? { Cookie: `${authCookie}=${token}` } : {},
  }).catch(() => null);
  if (response) await keepRenewedCookie(response);
  return response;
}
