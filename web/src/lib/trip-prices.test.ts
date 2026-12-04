import { describe, expect, it } from "vitest";
import { flightTime, hotelWords, legTimes, matchHotelPrice, stopsLabel, type PricedHotel } from "./trip-prices";

const priced = (name: string, latitude: number | null, longitude: number | null, perNight = 5000): PricedHotel => ({
  name,
  stars: 4,
  perNight,
  rating: 8.5,
  reviews: 100,
  seller: "Booking.com",
  latitude,
  longitude,
});

describe("hotelWords", () => {
  it("keeps the words that identify a hotel", () => {
    expect(hotelWords("ITC Grand Goa, a Luxury Collection Resort & Spa, Goa")).toEqual(["itc", "grand", "goa"]);
    expect(hotelWords("Hôtel Le Méridien")).toEqual(["le", "meridien"]);
  });
});

describe("matchHotelPrice", () => {
  const list = [priced("ITC Grand Goa, a Luxury Collection Resort & Spa, Goa", 15.3295, 73.8964, 35000), priced("W Goa", 15.6, 73.74, 35362)];

  it("matches the same hotel named a little differently at the same spot", () => {
    expect(matchHotelPrice({ name: "ITC Grand Goa Resort & Spa", latitude: 15.3296, longitude: 73.8965 }, list)?.perNight).toBe(35000);
  });

  it("gives no price for a similar name somewhere else", () => {
    expect(matchHotelPrice({ name: "ITC Grand Goa Resort & Spa", latitude: 15.55, longitude: 73.76 }, list)).toBeNull();
  });

  it("gives no price for a different hotel next door", () => {
    expect(matchHotelPrice({ name: "Sea Breeze Guest House", latitude: 15.3296, longitude: 73.8965 }, list)).toBeNull();
  });

  it("needs nearly the same name when a position is missing", () => {
    expect(matchHotelPrice({ name: "W Goa Hotel", latitude: null, longitude: null }, list)?.perNight).toBe(35362);
    expect(matchHotelPrice({ name: "Grand Goa Palace", latitude: null, longitude: null }, list)).toBeNull();
  });
});

describe("fare text", () => {
  it("says stops and flight time plainly", () => {
    expect([stopsLabel(0), stopsLabel(1), stopsLabel(2)]).toEqual(["Nonstop", "1 stop", "2 stops"]);
    expect([flightTime(70), flightTime(45), flightTime(120)]).toEqual(["1h 10m", "45m", "2h"]);
  });

  it("shows local times as sent and marks a next-day landing", () => {
    expect(legTimes("2027-01-15T11:25:00", "2027-01-15T12:35:00")).toBe("11:25 – 12:35");
    expect(legTimes("2027-01-15T23:10:00", "2027-01-16T01:05:00")).toBe("23:10 – 01:05 +1");
  });
});
