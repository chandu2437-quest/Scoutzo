using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Modules.Users.Infrastructure;

internal sealed class UserPreferencesQueries(IServiceProvider services, IConfiguration configuration) : IUserPreferencesQueries
{
    public async Task<UserPreferencesSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!ModuleDatabase.IsConfigured(configuration))
        {
            return null;
        }

        var db = services.GetRequiredService<UsersDbContext>();
        var p = await db.Preferences.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        return p is null ? null : new UserPreferencesSnapshot(p.Interests, p.Cuisines, p.MovieGenres, p.MovieLanguages);
    }
}
