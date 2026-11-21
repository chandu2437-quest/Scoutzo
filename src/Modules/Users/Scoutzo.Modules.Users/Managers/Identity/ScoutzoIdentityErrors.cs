using Microsoft.AspNetCore.Identity;

namespace Scoutzo.Modules.Users.Managers.Identity;

/// <summary>Plain-language password messages (they're shown under the password field as they are).</summary>
internal sealed class ScoutzoIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Use at least {length} characters." };

    public override IdentityError PasswordRequiresUpper() =>
        new() { Code = nameof(PasswordRequiresUpper), Description = "Add an uppercase letter (A–Z)." };

    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = "Add a number (0–9)." };

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "Add a special character, like ! @ # or ?." };
}
