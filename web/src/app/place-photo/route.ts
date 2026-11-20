import { NextResponse, type NextRequest } from "next/server";

const baseUrl = process.env.BINGERADAR_API_URL ?? "http://localhost:5080";
const photoName = /^places\/[A-Za-z0-9_-]{1,300}\/photos\/[A-Za-z0-9_-]{1,1000}$/;

/**
 * Place photos for <img> tags: asks our API for the provider's short-lived image URL and redirects to it, so the
 * provider key stays on the server. Google's terms don't allow storing these images, so nothing is cached here.
 */
export async function GET(request: NextRequest) {
  const name = request.nextUrl.searchParams.get("name") ?? "";
  const width = Math.min(Math.max(Number(request.nextUrl.searchParams.get("w")) || 480, 100), 1600);
  if (!photoName.test(name)) return new NextResponse(null, { status: 400 });

  const api = new URL("/api/discovery/places/photo", baseUrl);
  api.searchParams.set("name", name);
  api.searchParams.set("maxWidth", String(width));
  const response = await fetch(api, { cache: "no-store", headers: { Accept: "application/json" } }).catch(() => null);
  if (!response?.ok) return new NextResponse(null, { status: 404 });

  const { uri } = (await response.json()) as { uri?: string };
  if (!uri?.startsWith("https://")) return new NextResponse(null, { status: 404 });
  return NextResponse.redirect(uri, { status: 302, headers: { "Cache-Control": "private, max-age=600" } });
}
