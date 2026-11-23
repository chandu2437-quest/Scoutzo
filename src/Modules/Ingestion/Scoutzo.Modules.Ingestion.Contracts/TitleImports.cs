namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>
/// Adds a movie to the catalog from TMDB when another licensed source (e.g. a showtimes provider) knows it by IMDb id and the
/// catalog doesn't yet. The catalog stays TMDB's: nothing is created from the other source's data.
/// </summary>
public interface ITitleImporter
{
    /// <returns>The catalog id, or null when it can't be imported (TMDB or the database not configured, unknown id).</returns>
    Task<Guid?> ImportMovieByImdbAsync(string imdbId, CancellationToken cancellationToken);
}
