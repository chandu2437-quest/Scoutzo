import { describe, expect, it } from "vitest";
import { carLinks, datesLabel, daysBetween, flightLinks, hotelLinks, returnDate, tripDates } from "../trip-links";

describe("trip dates", () => {
  it("a trip's days count its first day", () => {
    expect(returnDate("2026-12-12", 4)).toBe("2026-12-15");
    expect(returnDate("2026-12-31", 2)).toBe("2027-01-01");
    expect(returnDate("2026-12-12", 1)).toBe("2026-12-12");
    expect(daysBetween("2026-12-12", "2026-12-15")).toBe(4);
    expect(daysBetween("2026-12-12", "2026-12-12")).toBe(1);
  });

  it("dates that aren't a trip of 1 to 14 days give no length", () => {
    expect(daysBetween("2026-12-15", "2026-12-12")).toBeNull();
    expect(daysBetween("2026-12-01", "2026-12-20")).toBeNull();
    expect(daysBetween("2026-12-01", "soon")).toBeNull();
  });

  it("booking sites get dates only for a leaving date that isn't in the past", () => {
    expect(tripDates("2026-12-12", 4, "2026-11-30")).toEqual({ start: "2026-12-12", end: "2026-12-15" });
    expect(tripDates(null, 4, "2026-11-30")).toBeNull();
    expect(tripDates("2026-11-01", 4, "2026-11-30")).toBeNull();
    expect(datesLabel({ start: "2026-12-12", end: "2026-12-15" })).toBe("Sat 12 Dec – Tue 15 Dec");
  });
});

describe("links out to check prices", () => {
  const dates = { start: "2026-12-12", end: "2026-12-15" };

  it("a hotel link carries the hotel, the place, the nights and the party", () => {
    const [booking, google] = hotelLinks("Hotel San José", "Austin, Texas", dates, 4);
    const q = new URL(booking.href).searchParams;
    expect(new URL(booking.href).origin).toBe("https://www.booking.com");
    expect(q.get("ss")).toBe("Hotel San José, Austin, Texas");
    expect([q.get("checkin"), q.get("checkout"), q.get("group_adults"), q.get("no_rooms")]).toEqual(["2026-12-12", "2026-12-15", "4", "2"]);
    expect(new URL(google.href).searchParams.get("q")).toBe("Hotel San José Austin, Texas 2026-12-12 to 2026-12-15");
  });

  it("without dates the links still search, with no dates made up", () => {
    const [booking, google] = hotelLinks(null, "Austin, Texas", null, 2);
    expect(new URL(booking.href).searchParams.has("checkin")).toBe(false);
    expect(new URL(google.href).searchParams.get("q")).toBe("hotels in Austin, Texas");
    expect(carLinks("Austin, Texas", null, "US")[0].href).toContain("google.com/search");
  });

  it("flights go to the destination's airport; Kayak only when both airports and dates are known", () => {
    const both = flightLinks("Dallas", "DFW", "AUS", dates, 2, "US");
    expect(new URL(both[0].href).searchParams.get("q")).toBe("Flights from DFW to AUS on 2026-12-12 through 2026-12-15");
    expect(both[1].href).toBe("https://www.kayak.com/flights/DFW-AUS/2026-12-12/2026-12-15/2adults");
    expect(flightLinks("Plano", null, "AUS", dates, 2, "US")).toHaveLength(1);
    expect(flightLinks("Dallas", "DFW", "AUS", null, 2, "US")).toHaveLength(1);
    expect(flightLinks("Hyderabad", "HYD", "GOI", dates, 2, "IN")[1].href).toContain("kayak.co.in");
  });

  it("a day trip still asks hotels and cars for one night", () => {
    const oneDay = { start: "2026-12-12", end: "2026-12-12" };
    expect(new URL(hotelLinks(null, "Waco, Texas", oneDay, 2)[0].href).searchParams.get("checkout")).toBe("2026-12-13");
    expect(carLinks("Waco, Texas", oneDay, "US")[0].href).toBe("https://www.kayak.com/cars/Waco%2CTexas/2026-12-12/2026-12-13");
  });
});
