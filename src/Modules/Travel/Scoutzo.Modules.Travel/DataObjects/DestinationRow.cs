using NetTopologySuite.Geometries;

namespace Scoutzo.Modules.Travel.DataObjects;

/// <summary>
/// <c>travel.Destinations</c>: the editorial destination catalogue. <see cref="Location"/> is a SQL Server
/// <c>geography</c> point (SRID 4326; X = longitude, Y = latitude) with a spatial index, so "within N km of here" is
/// answered by the database.
/// </summary>
internal sealed class DestinationRow
{
    public Guid Id { get; set; }

    public string Slug { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>State or union territory, by name ("Louisiana", "Kerala").</summary>
    public string Region { get; set; } = "";

    public string CountryCode { get; set; } = "";

    public Point Location { get; set; } = Point.Empty;

    /// <summary>Trip style codes, comma separated ("city,food").</summary>
    public string Styles { get; set; } = "";

    public int MinNights { get; set; }

    public int MaxNights { get; set; }

    /// <summary>Months (1–12) it is usually at its best, comma separated.</summary>
    public string BestMonths { get; set; } = "";

    public string Summary { get; set; } = "";

    /// <summary>The airport to fly into (IATA code), its name and straight-line km from the destination; all null when none is listed.</summary>
    public string? AirportCode { get; set; }

    public string? AirportName { get; set; }

    public int? AirportKm { get; set; }

    public bool IsPublished { get; set; } = true;
}
