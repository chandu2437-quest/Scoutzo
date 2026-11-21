namespace Scoutzo.Modules.Users.DataObjects;

/// <summary>Table row: one remembered search of a signed-in user.</summary>
internal sealed class SearchHistoryEntry
{
    private SearchHistoryEntry()
    {
    }

    public SearchHistoryEntry(Guid id, Guid userId, string kind, string value, string? label, DateTimeOffset searchedAt)
    {
        Id = id;
        UserId = userId;
        Kind = kind;
        Value = value;
        Label = label;
        SearchedAt = searchedAt;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string Kind { get; private set; } = "";

    public string Value { get; private set; } = "";

    public string? Label { get; private set; }

    public DateTimeOffset SearchedAt { get; private set; }
}
