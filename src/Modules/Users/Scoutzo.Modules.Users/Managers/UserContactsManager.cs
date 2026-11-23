using Microsoft.AspNetCore.Identity;
using Scoutzo.Modules.Users.Contracts;
using Scoutzo.Modules.Users.DataObjects;

namespace Scoutzo.Modules.Users.Managers;

/// <summary>A user's own email address and whether it's confirmed, for notifications they opted into (Identity is the account store).</summary>
internal sealed class UserContactsManager(UserManager<ScoutzoUser> users) : IUserContacts
{
    public async Task<UserContact?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await users.FindByIdAsync(userId.ToString());
        return user?.Email is { } email ? new UserContact(email, user.FirstName ?? user.DisplayName, user.EmailConfirmed) : null;
    }
}
