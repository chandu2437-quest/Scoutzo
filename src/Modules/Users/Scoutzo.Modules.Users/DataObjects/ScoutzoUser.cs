using Microsoft.AspNetCore.Identity;

namespace Scoutzo.Modules.Users.DataObjects;

/// <summary>An account. Identity handles email, password hash, lockout and security stamps.</summary>
public sealed class ScoutzoUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }

    /// <summary>Required at sign-up since 2026-11-21; null for older accounts.</summary>
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    /// <summary>ISO 3166-1 alpha-2 market the user chose, e.g. IN.</summary>
    public string? Country { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
