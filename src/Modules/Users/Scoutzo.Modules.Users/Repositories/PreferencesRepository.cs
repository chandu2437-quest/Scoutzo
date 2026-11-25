using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Scoutzo.Modules.Users.Repositories;

/// <summary>Preferences in SQL Server (EF Core).</summary>
internal sealed class PreferencesRepository(UsersDbContext db) : IPreferencesRepository
{
    public async Task<PreferencesRecord?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Preferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken) is { } p
            ? new PreferencesRecord(p.Interests, p.Cuisines, p.MovieGenres, p.MovieLanguages, p.UpdatedAt, p.StreamingServices)
            : null;

    public async Task SaveAsync(Guid userId, PreferencesRecord preferences, CancellationToken cancellationToken)
    {
        var row = await db.Preferences.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (row is null)
        {
            row = new UserPreferences(userId);
            db.Preferences.Add(row);
        }

        row.Replace(preferences.Interests, preferences.Cuisines, preferences.MovieGenres, preferences.MovieLanguages,
            preferences.StreamingServices ?? [], preferences.UpdatedAt);
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Without a database nobody can sign in, so there are never saved preferences.</summary>
internal sealed class EmptyPreferencesRepository : IPreferencesRepository
{
    public Task<PreferencesRecord?> GetAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<PreferencesRecord?>(null);

    public Task SaveAsync(Guid userId, PreferencesRecord preferences, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Preferences can't be saved without a database (ConnectionStrings:Scoutzo).");
}
