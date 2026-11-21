using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Users.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Remembers a signed-in viewer's place searches (the cuisine picked, the area searched) through the Users contract, so
/// suggestions can follow them. Never for signed-out visitors, and a failure never affects the search itself.
/// </summary>
internal sealed class SearchMemory(ICurrentUser currentUser, IRecentSearches recentSearches, ILogger<SearchMemory> logger)
{
    public async Task RememberPlaceSearchAsync(CuisineItem? cuisine, string? area, CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId || (cuisine is null && area is null))
        {
            return;
        }

        try
        {
            if (cuisine is not null)
            {
                await recentSearches.RecordAsync(userId, RecentSearchKinds.Cuisine, cuisine.Code, cuisine.Name, ct);
            }

            if (area is not null)
            {
                await recentSearches.RecordAsync(userId, RecentSearchKinds.Area, area, null, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Couldn't remember a place search");
        }
    }
}
