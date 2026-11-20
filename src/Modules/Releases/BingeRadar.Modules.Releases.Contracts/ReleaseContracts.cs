namespace BingeRadar.Modules.Releases.Contracts;

/// <summary>How a title reaches viewers in a country.</summary>
public enum ReleaseChannel
{
    /// <summary>In cinemas (TMDB release types 2 "limited" and 3 "theatrical").</summary>
    Theatrical,

    /// <summary>Digital / streaming release (TMDB type 4). The service is named only when the source names it.</summary>
    Ott,
}

/// <summary>Confirmed once the date has passed; dates still ahead are tentative because sources revise them.</summary>
public enum ReleaseConfidence
{
    Confirmed,
    Tentative,
}

/// <summary>Write side of Releases used by Ingestion.</summary>
public interface IReleaseImporter
{
    /// <summary>
    /// Replaces every release event that <paramref name="source"/> previously reported for the item with
    /// <paramref name="releases"/>. Other sources' events are kept.
    /// </summary>
    Task ReplaceAsync(Guid itemId, string source, IReadOnlyList<ImportedRelease> releases, CancellationToken cancellationToken);
}

/// <param name="Country">ISO 3166-1 alpha-2, upper case.</param>
/// <param name="Note">The source's note, e.g. "Re-release", "IMAX" or the streaming service it names ("ZEE5").</param>
public sealed record ImportedRelease(string Country, ReleaseChannel Channel, DateOnly ReleaseDate, string? Note);
