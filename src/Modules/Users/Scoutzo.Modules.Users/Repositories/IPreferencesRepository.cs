using Scoutzo.Modules.Users.BusinessObjects;

namespace Scoutzo.Modules.Users.Repositories;

/// <summary>Saved preferences (<c>users.Preferences</c>), one row per user.</summary>
internal interface IPreferencesRepository
{
    /// <returns>Null when the user never saved preferences.</returns>
    Task<PreferencesRecord?> GetAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Creates or replaces the user's preferences.</summary>
    Task SaveAsync(Guid userId, PreferencesRecord preferences, CancellationToken cancellationToken);
}
