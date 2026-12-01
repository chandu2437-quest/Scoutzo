using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Scoutzo.Modules.Context.Contracts;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Context.ExternalServices.NagerDate;

/// <summary>Configuration section <c>NagerDate</c>: the public holiday API (date.nager.at; open source, no key).</summary>
internal sealed class NagerDateOptions
{
    public const string Section = "NagerDate";

    [Required]
    public Uri BaseUrl { get; set; } = new("https://date.nager.at/api/v3/");
}

/// <summary>Public holidays per country and year from Nager.Date (no India coverage). Cached a day; empty on failure.</summary>
internal interface IHolidayFeed
{
    Task<IReadOnlyList<HolidayInfo>?> GetAsync(string country, int year, CancellationToken cancellationToken);
}

internal sealed class NagerDateClient(HttpClient http, IMemoryCache cache, ILogger<NagerDateClient> logger) : IHolidayFeed
{
    public const string SourceName = "Nager.Date";

    /// <summary>Countries Nager.Date covers that we serve; India isn't one (checked 2026-11-25).</summary>
    private static readonly HashSet<string> Covered = new(StringComparer.OrdinalIgnoreCase) { "US" };

    public async Task<IReadOnlyList<HolidayInfo>?> GetAsync(string country, int year, CancellationToken cancellationToken)
    {
        if (!Covered.Contains(country))
        {
            return null;
        }

        return await cache.GetOrCreateAsync($"nager:{country}:{year}", async entry =>
        {
            try
            {
                var days = await http.GetFromJsonAsync<List<NagerHoliday>>($"PublicHolidays/{year}/{country.ToUpperInvariant()}", cancellationToken) ?? [];
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);
                return (IReadOnlyList<HolidayInfo>)[.. days
                    // Public holidays only: observances and school/bank-only days don't give people a day off.
                    .Where(d => d.Types?.Contains("Public") == true && DateOnly.TryParse(d.Date, out _))
                    .Select(d => new HolidayInfo(DateOnly.Parse(d.Date!, System.Globalization.CultureInfo.InvariantCulture), d.Name ?? d.LocalName ?? "Holiday",
                        country.ToUpperInvariant(),
                        [.. (d.Counties ?? []).Select(c => c.Contains('-') ? c[(c.IndexOf('-') + 1)..] : c)],
                        SourceName))];
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                logger.LogWarning("Nager.Date holidays for {Country} {Year} couldn't be loaded: {Error}", country, year, ex.Message);
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return null;
            }
        });
    }

    private sealed record NagerHoliday(
        [property: JsonPropertyName("date")] string? Date,
        [property: JsonPropertyName("localName")] string? LocalName,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("counties")] List<string>? Counties,
        [property: JsonPropertyName("types")] List<string>? Types);
}
