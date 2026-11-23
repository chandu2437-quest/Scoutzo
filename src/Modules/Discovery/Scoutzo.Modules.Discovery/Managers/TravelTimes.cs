using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Travel between two stops (Routing &amp; Weather spec §3 TravelTimeService): the routing provider's road duration for the
/// departure time when available; otherwise an estimate from straight-line distance, labelled "estimate" (never presented
/// as a route). Short hops are walked.
/// </summary>
internal sealed class TravelTimes(IRoutingProvider routing, ILogger<TravelTimes> logger)
{
    public const string Estimate = "estimate";
    public const int WalkUpToMeters = 1_200;
    private const double WalkMetersPerMinute = 75;   // ~4.5 km/h, plus a detour factor below
    private const double DriveMetersPerMinute = 350; // ~21 km/h city average, straight-line
    private const double ScooterMetersPerMinute = 400;

    public async Task<PlanLeg> LegAsync(string country, string from, string to, (double Lat, double Lng) a, (double Lat, double Lng) b,
        TravelMode preferred, DateTimeOffset departureUtc, int bufferMinutes, CancellationToken ct)
    {
        var straight = NearbyPlacesManager.DistanceMeters(a.Lat, a.Lng, b.Lat, b.Lng);
        var mode = straight <= WalkUpToMeters ? TravelMode.Walk : preferred == TravelMode.Walk ? TravelMode.Car : preferred;
        try
        {
            if (await routing.RouteAsync(new RouteQuery(country, a.Lat, a.Lng, b.Lat, b.Lng, mode, departureUtc), ct) is { } route)
            {
                return new PlanLeg(from, to, mode, route.DistanceMeters, Math.Max(1, (int)Math.Ceiling(route.DurationSeconds / 60.0)),
                    bufferMinutes, route.ProviderName, route.TrafficAware);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Routing failed; using an estimate.");
        }

        return EstimateLeg(from, to, straight, mode, bufferMinutes);
    }

    internal static PlanLeg EstimateLeg(string from, string to, double straightMeters, TravelMode mode, int bufferMinutes)
    {
        var road = straightMeters * (mode == TravelMode.Walk ? 1.25 : 1.35);
        var speed = mode switch
        {
            TravelMode.Walk => WalkMetersPerMinute,
            TravelMode.Scooter => ScooterMetersPerMinute,
            _ => DriveMetersPerMinute,
        };
        return new PlanLeg(from, to, mode, (int)Math.Round(road), Math.Max(1, (int)Math.Ceiling(road / speed)), bufferMinutes, Estimate, false);
    }
}
