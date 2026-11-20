using BingeRadar.Modules.Collections.Contracts;
using BingeRadar.SharedKernel;

namespace BingeRadar.Modules.Collections.Application;

/// <param name="PreviewPosters">Poster paths of up to four recently saved titles, for a collage.</param>
public sealed record CollectionSummary(
    Guid Id,
    string Name,
    bool IsDefault,
    int ItemCount,
    IReadOnlyList<string> PreviewPosters,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>A saved item with enough detail to show a card.</summary>
/// <param name="Available">False when the saved title or experience no longer exists.</param>
/// <param name="Kind">The title's content kind (movie, series), or "experience".</param>
/// <param name="Summary">A one-line description (experiences only).</param>
public sealed record SavedItem(
    SavedItemType ItemType,
    Guid ItemId,
    DateTimeOffset AddedAt,
    bool Available,
    string? Title,
    string? Kind,
    string? PosterPath,
    int? ReleaseYear,
    string? OriginalLanguage,
    double? VoteAverage,
    string? Summary);

public sealed record CollectionDetails(CollectionSummary Collection, PagedResult<SavedItem> Items);

/// <summary>One of the user's collections and whether it holds a given item (for "Save to…" menus).</summary>
public sealed record CollectionMembership(Guid Id, string Name, bool IsDefault, bool Contains);

public sealed record CreateCollectionRequest(string? Name);

public sealed record RenameCollectionRequest(string? Name);

public sealed record AddItemRequest(SavedItemType? ItemType, Guid? ItemId);

internal enum Outcome
{
    Ok,
    NotFound,
    Conflict,
    LimitReached,
    Invalid,
}

internal sealed record Result<T>(Outcome Outcome, T? Value = default, string? Error = null)
{
    public static Result<T> Ok(T value) => new(Outcome.Ok, value);
    public static Result<T> Fail(Outcome outcome, string error) => new(outcome, default, error);
}
