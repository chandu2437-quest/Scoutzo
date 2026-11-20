using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using BingeRadar.Modules.Catalog.Contracts;

namespace BingeRadar.Modules.Ingestion.Infrastructure.Tmdb;

/// <summary>Maps TMDB records to the Catalog's import contract.</summary>
internal static class TmdbMapper
{
    public const string Source = "tmdb";

    /// <summary>TMDB's TV genres combine two movie genres; split them so genre filters work across movies and series.</summary>
    private static readonly Dictionary<string, ImportedTerm[]> CombinedGenres = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Action & Adventure"] = [new("action", "Action"), new("adventure", "Adventure")],
        ["Sci-Fi & Fantasy"] = [new("science-fiction", "Science Fiction"), new("fantasy", "Fantasy")],
        ["War & Politics"] = [new("war", "War"), new("politics", "Politics")],
    };

    public static string MovieKey(int id) => $"movie:{id.ToString(CultureInfo.InvariantCulture)}";

    public static string TvKey(int id) => $"tv:{id.ToString(CultureInfo.InvariantCulture)}";

    public static ImportedCatalogItem ToImport(TmdbMovie movie)
    {
        var attributes = new JsonObject();
        AddIfPresent(attributes, "status", movie.Status is null ? null : Slugify(movie.Status));
        AddIfPresent(attributes, "tagline", movie.Tagline);

        return new ImportedCatalogItem(
            Source,
            ExternalIds(MovieKey(movie.Id), movie.ExternalIds),
            Kind: "movie",
            Title: movie.Title.Trim(),
            OriginalTitle: (movie.OriginalTitle ?? movie.Title).Trim(),
            OriginalLanguage: NormalizeLanguage(movie.OriginalLanguage),
            Overview: NullIfBlank(movie.Overview),
            ReleaseDate: ParseDate(movie.ReleaseDate),
            RuntimeMinutes: movie.Runtime is > 0 ? movie.Runtime : null,
            PosterPath: NullIfBlank(movie.PosterPath),
            BackdropPath: NullIfBlank(movie.BackdropPath),
            movie.VoteAverage,
            movie.VoteCount,
            movie.Popularity,
            Genres(movie.Genres),
            attributes);
    }

    public static ImportedCatalogItem ToImport(TmdbTv tv)
    {
        var attributes = new JsonObject();
        if (tv.NumberOfSeasons is > 0)
        {
            attributes["seasons"] = tv.NumberOfSeasons;
        }

        if (tv.NumberOfEpisodes is > 0)
        {
            attributes["episodes"] = tv.NumberOfEpisodes;
        }

        if (tv.EpisodeRunTime is [var runtime, ..] && runtime > 0)
        {
            attributes["episodeRuntimeMinutes"] = runtime;
        }

        AddIfPresent(attributes, "status", tv.Status is null ? null : SeriesStatus(tv.Status));
        AddIfPresent(attributes, "tagline", tv.Tagline);

        return new ImportedCatalogItem(
            Source,
            ExternalIds(TvKey(tv.Id), tv.ExternalIds),
            Kind: "series",
            Title: tv.Name.Trim(),
            OriginalTitle: (tv.OriginalName ?? tv.Name).Trim(),
            OriginalLanguage: NormalizeLanguage(tv.OriginalLanguage),
            Overview: NullIfBlank(tv.Overview),
            ReleaseDate: ParseDate(tv.FirstAirDate),
            RuntimeMinutes: null,
            PosterPath: NullIfBlank(tv.PosterPath),
            BackdropPath: NullIfBlank(tv.BackdropPath),
            tv.VoteAverage,
            tv.VoteCount,
            tv.Popularity,
            Genres(tv.Genres),
            attributes);
    }

    /// <summary>Lowercase, ASCII, hyphen-separated: "Science Fiction" → <c>science-fiction</c>.</summary>
    public static string Slugify(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(c);
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark &&
                     builder.Length > 0 && builder[builder.Length - 1] != '-')
            {
                builder.Append('-');
            }
        }

        return builder.ToString().Trim('-');
    }

    private static List<ImportedTerm> Genres(IReadOnlyList<TmdbGenre>? genres) =>
    [
        .. (genres ?? [])
            .SelectMany(g => CombinedGenres.TryGetValue(g.Name, out var split) ? split : [new ImportedTerm(Slugify(g.Name), g.Name)])
            .Where(t => t.Code.Length > 0)
            .DistinctBy(t => t.Code),
    ];

    private static Dictionary<string, string> ExternalIds(string tmdbKey, TmdbExternalIds? ids)
    {
        var result = new Dictionary<string, string> { [Source] = tmdbKey };
        if (ids?.ImdbId is { Length: > 0 } imdb && imdb.StartsWith("tt", StringComparison.Ordinal))
        {
            result["imdb"] = imdb;
        }

        return result;
    }

    /// <summary>TMDB series status ("Returning Series", "Ended", ...) as a camelCase code.</summary>
    private static string SeriesStatus(string status) => status switch
    {
        "Returning Series" => "returning",
        "Ended" => "ended",
        "Canceled" => "canceled",
        "In Production" => "inProduction",
        "Planned" => "planned",
        "Pilot" => "pilot",
        _ => Slugify(status),
    };

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? "xx" : language.Trim().ToLowerInvariant();

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void AddIfPresent(JsonObject attributes, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            attributes[name] = value.Trim();
        }
    }
}
