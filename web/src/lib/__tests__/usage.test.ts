import { describe, expect, it } from "vitest";
import { classifyOutbound, surfaceOf } from "../usage";

const own = "scoutzo.app";

describe("usage: which screen", () => {
  it("names the screen from the first part of the address", () => {
    expect(surfaceOf("/")).toBe("home");
    expect(surfaceOf("/discover/date-night")).toBe("occasion");
    expect(surfaceOf("/experiences/abc")).toBe("idea");
    expect(surfaceOf("/title/0191")).toBe("title");
    expect(surfaceOf("/releases")).toBe("movies");
    expect(surfaceOf("/restaurants")).toBe("places");
    expect(surfaceOf("/trips")).toBe("trips");
    expect(surfaceOf("/p/secret-token")).toBe("shared-plan");
    expect(surfaceOf("/plans/new")).toBe("builder");
    expect(surfaceOf("/plans/0191/edit")).toBe("builder");
    expect(surfaceOf("/plans/0191")).toBe("plan");
  });

  it("counts nothing on account, sign-in and invitation pages", () => {
    for (const path of ["/login", "/register", "/account", "/preferences", "/i/token", "/reset-password"]) expect(surfaceOf(path)).toBeNull();
  });
});

describe("usage: links out", () => {
  it("names the kind of site and a fixed provider, never the address", () => {
    expect(classifyOutbound("https://www.booking.com/searchresults.html?ss=Austin&checkin=2026-12-05", own)).toEqual({ target: "hotel", provider: "booking-com" });
    expect(classifyOutbound("https://www.google.com/travel/search?q=hotels+in+Austin", own)).toEqual({ target: "hotel", provider: "google-hotels" });
    expect(classifyOutbound("https://www.google.com/travel/flights?q=DFW+to+BNA", own)).toEqual({ target: "flight", provider: "google-flights" });
    expect(classifyOutbound("https://www.kayak.co.in/cars/Goa", own)).toEqual({ target: "car", provider: "kayak" });
    expect(classifyOutbound("https://www.google.com/maps/dir/?api=1&destination_place_id=abc", own)).toEqual({ target: "directions", provider: "google-maps" });
    expect(classifyOutbound("https://www.google.com/maps/search/?api=1&query=x", own)).toEqual({ target: "maps", provider: "google-maps" });
    expect(classifyOutbound("https://maps.google.com/?cid=1", own)).toEqual({ target: "maps", provider: "google-maps" });
    expect(classifyOutbound("https://www.themoviedb.org/movie/603", own)).toEqual({ target: "reference", provider: "tmdb" });
    expect(classifyOutbound("https://www.imdb.com/title/tt0133093", own)).toEqual({ target: "reference", provider: "imdb" });
    expect(classifyOutbound("https://www.justwatch.com", own)).toEqual({ target: "streaming", provider: "justwatch" });
  });

  it("calls any other site a website, with no name", () => {
    expect(classifyOutbound("https://joes-diner.example/menu?table=4", own)).toEqual({ target: "website" });
  });

  it("lets a link say what it is, and takes only a clean provider name from it", () => {
    expect(classifyOutbound("https://tickets.example/book/123", own, "booking", "fandango")).toEqual({ target: "booking", provider: "fandango" });
    expect(classifyOutbound("https://tickets.example/book/123", own, "booking", "Jane Doe <j@x.y>")).toEqual({ target: "booking", provider: undefined });
    expect(classifyOutbound("https://tickets.example/book/123", own, "not-a-kind")).toEqual({ target: "website" });
  });

  it("ignores our own pages, sharing with a friend and things that aren't web links", () => {
    expect(classifyOutbound("/movies", own)).toBeNull();
    expect(classifyOutbound("https://scoutzo.app/p/token", own)).toBeNull();
    expect(classifyOutbound("https://www.scoutzo.app/about", own)).toBeNull();
    expect(classifyOutbound("https://wa.me/?text=join%20my%20plan", own)).toBeNull();
    expect(classifyOutbound("mailto:someone@example.com", own)).toBeNull();
    expect(classifyOutbound("tel:+15551234567", own)).toBeNull();
  });
});
