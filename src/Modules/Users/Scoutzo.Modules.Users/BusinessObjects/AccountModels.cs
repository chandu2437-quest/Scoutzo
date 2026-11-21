namespace Scoutzo.Modules.Users.BusinessObjects;

/// <summary>All fields are required. The display name starts as the first name (editable later).</summary>
public sealed record RegisterRequest(string? FirstName, string? LastName, string? Email, string? Password);

public sealed record LoginRequest(string? Email, string? Password);

/// <summary>Only the fields to change; null leaves a field as it is.</summary>
public sealed record UpdateMeRequest(string? DisplayName, string? Country);

/// <summary>From the link in a confirmation email: <c>user</c> and <c>token</c> query values.</summary>
public sealed record VerifyEmailRequest(Guid? UserId, string? Token);

public sealed record ForgotPasswordRequest(string? Email);

/// <summary>From the link in a password-reset email, plus the new password.</summary>
public sealed record ResetPasswordRequest(Guid? UserId, string? Token, string? Password);

/// <param name="FirstName">Null for accounts created before names were collected.</param>
public sealed record MeResponse(
    Guid Id, string DisplayName, string? FirstName, string? LastName, string Email, bool EmailConfirmed, string? Country, DateTimeOffset CreatedAt);

/// <summary>What an account operation came to; the endpoints turn it into a status code.</summary>
internal enum AccountOutcome
{
    Ok,

    /// <summary>Validation failed: see <see cref="AccountResult{T}.Errors"/>.</summary>
    Invalid,

    /// <summary>The signed-in user no longer exists.</summary>
    Unauthorized,

    /// <summary>Wrong email or password (the same answer for an unknown email).</summary>
    InvalidCredentials,

    /// <summary>Too many failed sign-ins; locked for a while.</summary>
    LockedOut,

    /// <summary>An email link (confirmation or reset) that is invalid, used or expired.</summary>
    InvalidLink,

    /// <summary>Nothing to do (e.g. the email is already confirmed).</summary>
    AlreadyDone,
}

internal sealed record AccountResult<T>(AccountOutcome Outcome, T? Value = default, Dictionary<string, string[]>? Errors = null)
{
    public static AccountResult<T> Ok(T value) => new(AccountOutcome.Ok, value);

    public static AccountResult<T> Fail(AccountOutcome outcome) => new(outcome);

    public static AccountResult<T> Invalid(Dictionary<string, string[]> errors) => new(AccountOutcome.Invalid, default, errors);
}
