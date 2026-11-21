namespace Scoutzo.Modules.Users.Contracts;

/// <summary>The kinds of searches remembered for a signed-in user.</summary>
public static class RecentSearchKinds
{
    /// <summary>A cuisine picked on a food idea (value: cuisine code).</summary>
    public const string Cuisine = "cuisine";

    /// <summary>An area searched for places (value: the area text).</summary>
    public const string Area = "area";

    /// <summary>An idea opened (value: experience id).</summary>
    public const string Idea = "idea";

    /// <summary>A title search (value: the search text).</summary>
    public const string Movie = "movie";
}

/// <param name="Kind">One of <see cref="RecentSearchKinds"/>.</param>
/// <param name="Label">What to show, e.g. "South Indian"; null when the value itself reads well.</param>
public sealed record RecentSearch(string Kind, string Value, string? Label, DateTimeOffset SearchedAt);

/// <summary>
/// A signed-in user's recent searches (the newest 20, one entry per kind and value). Used to personalise suggestions;
/// the user can see and delete them. Never kept for signed-out visitors.
/// </summary>
public interface IRecentSearches
{
    /// <summary>Remembers a search (moving it to the top if it was already there). Unknown kinds are ignored.</summary>
    Task RecordAsync(Guid userId, string kind, string value, string? label, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<RecentSearch>> GetAsync(Guid userId, CancellationToken cancellationToken);
}
