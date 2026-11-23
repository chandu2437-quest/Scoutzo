namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <summary>An official warning, word for word. Its headline states the warning's own period (e.g. "until November 25 at 9:00AM").</summary>
/// <param name="Ends">Local "yyyy-MM-ddTHH:mm" this notice expires (it may be renewed): not the end of the weather event, so
/// pages show the headline's wording rather than this time.</param>
public sealed record WeatherWarning(
    string? Event,
    string Headline,
    string? Severity,
    string? Urgency,
    string? Ends,
    string? Instruction,
    string? Description);

/// <summary>
/// Weather for the viewer's city or position right now (home's welcome line): the current hour's forecast, rain in the
/// next hours, sunset, air quality, active official warnings and one plain suggestion. Temperatures are Celsius; the web
/// shows Fahrenheit in the US.
/// </summary>
/// <param name="RainFrom">Local "HH:mm" of the first hour in the next 6 with a rain chance of 50% or more.</param>
/// <param name="Advice">One line from fixed thresholds (rain, heat, wind, air quality, warnings), never an AI judgement.</param>
public sealed record WeatherNow(
    bool Supported,
    string? Provider,
    string? Attribution,
    string? Near,
    double? TemperatureC,
    string? Condition,
    bool? IsDay,
    int? ChanceOfRainNext6Hours,
    string? RainFrom,
    double? HighC,
    double? LowC,
    string? Sunset,
    int? AirQualityIndex,
    IReadOnlyList<WeatherWarning> Warnings,
    string? Advice,
    DateTimeOffset? CheckedAt,
    string? Note);
