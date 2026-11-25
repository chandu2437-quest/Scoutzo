# Routing and weather

Implementation record for *Routing & weather integrations* (`Scoutzo_Routing_Weather_Implementation.docx`), a companion to
the Dynamic Experience engine (`docs/experience-engine-implementation.md`).

## Providers (owner's decisions, 2026-11-23)

| Capability | Provider | Countries | Production |
|---|---|---|---|
| Routes and time zones | **HERE**: Routing v8 (car, pedestrian, scooter, traffic for the departure time); reverse geocoding (`show=tz`) | US, IN | On (`FeatureManagement:LiveData.here`) |
| Weather | **WeatherAPI.com**: forecast (hourly), sunrise/sunset, official alerts, air quality | US, IN | On (`FeatureManagement:LiveData.weatherapi`) |

- **Keys:** `Here:ApiKey` and `WeatherApi:ApiKey` live in user-secrets for development and in Key Vault for production
  (`here-api-key`, `weatherapi-api-key`).
  - **New deployments:** `infra/main.bicep` and `provision.sh` wire them.
  - **Existing deployments:** run `scripts/azure/add-live-data-keys.sh`.
  - **Placeholder:** `not-configured` counts as no key.
- **Not used:**
  - NWS (WeatherAPI already relays US alerts);
  - HERE Discover (Google Places has richer venue data);
  - Mappls, TomTom, OSRM: they can be compared later behind the same `IRouteSource`.
- **To verify before relying on them at scale:**
  - whether HERE's plan allows commercial use, and how long results may be cached;
  - WeatherAPI's plan after its trial (forecast days dropping from 7 to 3 would limit weekend weather);
  - Google's terms on using Places coordinates with another routing provider. We only send coordinates and show times,
    never Google places on a HERE map.

## How it's built

- **Contracts** (Ingestion): `IRoutingProvider` (`RouteAsync`, `TimeZoneAtAsync`) and `IWeatherProvider`
  (`ForecastAsync`), answered through the live-data registry (`LiveDataCapability.Routes` / `.Weather`), so country,
  flag, priority and credentials decide which provider is used.
- **HERE** (`ExternalServices/Here/HereClient`):
  - **Routes:** keyed by mode, points rounded to ~100 m and a 15-minute departure bucket, cached 30 minutes.
  - **Time zones:** per ~10 km, cached a week.
  - **Retries:** at most one.
- **WeatherAPI** (`ExternalServices/WeatherApi/WeatherApiClient`): per ~10 km cell and horizon, cached an hour.
  - **Alerts:** repeats for several zones are merged and expired ones dropped. Each keeps the issuer's wording (event,
    headline, severity, urgency, instruction, description).
  - **Expiry field:** `expires` is when the *notice* expires, not when the weather event ends. Pages show the headline,
    which states the warning's own period.
- **Memory only:** nothing routing or weather related is written to SQL.

## Where it's used

- **Travel between plan steps** (`TravelTimes`):
  - **HERE first:** the route at the planned departure time. Hops of 1.2 km or less are walked; otherwise the viewer's
    mode is used (car by default, scooter if chosen).
  - **Fallback:** a straight-line estimate labelled `source: "estimate"`, never presented as a route. A plan whose legs
    include estimates warns about them.
- **Planning context:** without a browser zone, the time zone at the city's or position's point (HERE) is used. That
  beats the state table, e.g. El Paso → America/Denver.
- **Composer** (`ExperienceComposer`):
  - each candidate shows the forecast for its start hour (temperature, rain chance, condition, sunset, alerts);
  - steps named by a template's `outdoor` rule are warned after sunset, at 60%+ rain or under an official warning.
- **Home** (`POST /api/discovery/weather`, web `WeatherBadge` beside the city, details in a popover; `WeatherAlert` under the greeting for official warnings): the chosen city's weather.
  - **Shown:** °F in the US, °C in India; today's high and low and sunset.
  - **Suggestions:** one line from fixed thresholds (warning > rain ≥ 60% > heat ≥ 37 °C > wind ≥ 40 km/h > AQI ≥ 4),
    never an AI judgement.
  - **Warnings:** each official warning (e.g. "Freeze Warning", "Flood Watch") is shown as issued, with the issuer's
    instructions behind "What to do".

## Not yet (spec P1/P2)

- **Matrix routing and isoline filters:** filter by travel time (e.g. within 20 minutes).
- **Reminders:** weather checks 24 h and 2 h before outdoor plans; "leave by" and traffic notifications through the Worker.
- **Later:** public transit, waypoint sequencing for multi-stop trails, licensed severe-alert feeds, map images.
