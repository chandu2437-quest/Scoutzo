using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.Contracts;
using Scoutzo.Modules.Users.Repositories;

namespace Scoutzo.Modules.Users.Managers;

/// <summary>
/// A signed-in user's recent searches: the newest <see cref="Keep"/>, one per kind and value. They personalise suggestions
/// (Home's food and activity rows) and the user can see, delete and clear them on the Preferences page.
/// </summary>
internal sealed class RecentSearchesManager(ISearchHistoryRepository history, TimeProvider time) : IRecentSearches
{
    public const int Keep = 20;
    public const int MaxValueLength = 200;
    public const int MaxLabelLength = 100;

    private static readonly HashSet<string> Kinds =
        [RecentSearchKinds.Cuisine, RecentSearchKinds.Area, RecentSearchKinds.Idea, RecentSearchKinds.Movie];

    public async Task RecordAsync(Guid userId, string kind, string value, string? label, CancellationToken cancellationToken)
    {
        if (Clean(kind, value, label) is not { } entry)
        {
            return;
        }

        await history.AddAsync(userId, entry.Kind, entry.Value, entry.Label, time.GetUtcNow(), Keep, cancellationToken);
    }

    public async Task<IReadOnlyList<RecentSearch>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        [.. (await history.ListAsync(userId, Keep, cancellationToken)).Select(s => new RecentSearch(s.Kind, s.Value, s.Label, s.SearchedAt))];

    /// <summary>For the account's list (with ids, so entries can be deleted).</summary>
    public async Task<RecentSearchesResponse> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        new(await history.ListAsync(userId, Keep, cancellationToken));

    /// <returns>Validation errors; empty when recorded.</returns>
    public async Task<Dictionary<string, string[]>> RecordFromRequestAsync(Guid userId, RecordSearchRequest request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (Clean(request.Kind, request.Value, request.Label) is not { } entry)
        {
            errors["search"] = [$"kind must be one of {string.Join(", ", Kinds)}, with a value of 1 to {MaxValueLength} characters."];
            return errors;
        }

        await history.AddAsync(userId, entry.Kind, entry.Value, entry.Label, time.GetUtcNow(), Keep, cancellationToken);
        return errors;
    }

    public Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken) => history.DeleteAsync(userId, id, cancellationToken);

    public Task ClearAsync(Guid userId, CancellationToken cancellationToken) => history.ClearAsync(userId, cancellationToken);

    /// <summary>Known kind, trimmed value and label within limits; null otherwise.</summary>
    private static (string Kind, string Value, string? Label)? Clean(string? kind, string? value, string? label)
    {
        var k = kind?.Trim().ToLowerInvariant();
        var v = value?.Trim();
        if (k is null || !Kinds.Contains(k) || string.IsNullOrEmpty(v) || v.Length > MaxValueLength || v.Any(char.IsControl))
        {
            return null;
        }

        var l = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        if (l is { Length: > MaxLabelLength })
        {
            l = l[..MaxLabelLength];
        }

        return (k, v, l);
    }
}
