namespace Scoutzo.Modules.Users.DataObjects;

/// <summary>One row per user who saved preferences. Lists are stored as JSON arrays of codes.</summary>
public sealed class UserPreferences
{
    private UserPreferences()
    {
    }

    public UserPreferences(Guid userId)
    {
        UserId = userId;
    }

    public Guid UserId { get; private set; }

    public List<string> Interests { get; private set; } = [];

    public List<string> Cuisines { get; private set; } = [];

    public List<string> MovieGenres { get; private set; } = [];

    public List<string> MovieLanguages { get; private set; } = [];

    public DateTimeOffset UpdatedAt { get; private set; }

    public void Replace(
        IReadOnlyList<string> interests,
        IReadOnlyList<string> cuisines,
        IReadOnlyList<string> movieGenres,
        IReadOnlyList<string> movieLanguages,
        DateTimeOffset now)
    {
        Interests = [.. interests];
        Cuisines = [.. cuisines];
        MovieGenres = [.. movieGenres];
        MovieLanguages = [.. movieLanguages];
        UpdatedAt = now;
    }
}
