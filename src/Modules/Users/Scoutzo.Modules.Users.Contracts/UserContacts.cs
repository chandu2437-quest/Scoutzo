namespace Scoutzo.Modules.Users.Contracts;

/// <summary>Where to reach a user for an email they asked for (e.g. a plan reminder).</summary>
/// <param name="Email">The account's address.</param>
/// <param name="Name">First name (or display name), for the greeting; null if unknown.</param>
/// <param name="EmailConfirmed">True once the user proved the address is theirs; reminders go only to confirmed addresses.</param>
public sealed record UserContact(string Email, string? Name, bool EmailConfirmed);

/// <summary>Contact details for a user's own notifications. Never for marketing or for sharing with other users.</summary>
public interface IUserContacts
{
    /// <returns>Null for an unknown or deleted user.</returns>
    Task<UserContact?> GetAsync(Guid userId, CancellationToken cancellationToken);
}
