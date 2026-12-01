using System.ComponentModel.DataAnnotations;

namespace Scoutzo.Modules.Travel.BusinessObjects;

/// <summary>Configuration section <c>Travel</c>.</summary>
internal sealed class TravelOptions
{
    public const string Section = "Travel";

    /// <summary>How long a spatial search (and the catalogue list) is kept in memory, so trips don't keep the database awake. 0 = off.</summary>
    [Range(0, 1440)]
    public int CacheMinutes { get; set; } = 60;

    /// <summary>The most destinations one spatial search returns (spec V3 §7: candidate cap).</summary>
    [Range(5, 500)]
    public int CandidateCap { get; set; } = 80;

    /// <summary>How many of the best drives get a real road route from the routing provider per search (spec V3: route top 5–10). 0 = estimates only.</summary>
    [Range(0, 20)]
    public int RouteTop { get; set; } = 5;

    /// <summary>How long a destination's places (stays, sights, restaurants) are kept in memory for itineraries, so changing one stop costs no new search. 0 = off.</summary>
    [Range(0, 60)]
    public int PlacesCacheMinutes { get; set; } = 10;

    /// <summary>Per country: currency, units, budget slider bounds and the assumptions behind driving estimates.</summary>
    [Required, MinLength(1)]
    public Dictionary<string, TravelCountryOptions> Countries { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class TravelCountryOptions
{
    [Required, RegularExpression("^[A-Z]{3}$")]
    public string Currency { get; set; } = "";

    /// <summary>"mi" or "km".</summary>
    [Required, RegularExpression("^(mi|km)$")]
    public string DistanceUnit { get; set; } = "km";

    [Range(1, 100_000_000)]
    public decimal BudgetMin { get; set; }

    [Range(1, 100_000_000)]
    public decimal BudgetMax { get; set; }

    [Range(1, 1_000_000)]
    public decimal BudgetStep { get; set; }

    [Range(1, 100_000_000)]
    public decimal BudgetDefault { get; set; }

    /// <summary>Average speed over a whole drive, stops included, used to estimate drive time from distance.</summary>
    [Range(20, 130)]
    public double DriveKmPerHour { get; set; }

    /// <summary>Road distance as a multiple of straight-line distance.</summary>
    [Range(1.0, 2.0)]
    public double RoadFactor { get; set; } = 1.25;

    /// <summary>Fuel for 100 km in one car, in the country's currency. An assumption, shown to the traveller with <see cref="FuelAssumption"/>.</summary>
    [Range(0.01, 100_000)]
    public decimal FuelCostPer100Km { get; set; }

    /// <summary>The assumption in words, e.g. "fuel at about $3.20 a gallon and 27 mpg".</summary>
    [Required]
    public string FuelAssumption { get; set; } = "";

    [Range(1, 9)]
    public int PeoplePerCar { get; set; } = 5;
}
