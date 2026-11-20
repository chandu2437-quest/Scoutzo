using Microsoft.AspNetCore.Identity;

namespace BingeRadar.Modules.Users.Domain;

/// <summary>An account. Identity handles email, password hash, lockout and security stamps.</summary>
public sealed class QuestUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }

    /// <summary>ISO 3166-1 alpha-2 market the user chose, e.g. IN.</summary>
    public string? Country { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
