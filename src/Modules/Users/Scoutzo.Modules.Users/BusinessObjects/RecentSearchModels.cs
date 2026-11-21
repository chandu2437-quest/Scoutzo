namespace Scoutzo.Modules.Users.BusinessObjects;

/// <summary>A remembered search as stored (and as the account's list shows it).</summary>
public sealed record RecentSearchItem(Guid Id, string Kind, string Value, string? Label, DateTimeOffset SearchedAt);

/// <summary>The newest first.</summary>
public sealed record RecentSearchesResponse(IReadOnlyList<RecentSearchItem> Items);

/// <summary>A search the web app remembers for the signed-in user (an idea opened, a title search).</summary>
public sealed record RecordSearchRequest(string? Kind, string? Value, string? Label);
