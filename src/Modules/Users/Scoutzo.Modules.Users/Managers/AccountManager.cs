using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.DataObjects;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Users.Managers;

/// <summary>
/// Accounts: sign-up (all fields required), sign-in with lockout, profile, email confirmation and password reset.
/// ASP.NET Core Identity is the account store here (<see cref="UserManager{TUser}"/> wraps the users tables and
/// <see cref="SignInManager{TUser}"/> the auth cookie), so this manager works with its <see cref="ScoutzoUser"/> directly:
/// the one documented exception to "managers never see data objects" (docs/architecture.md).
/// </summary>
internal sealed class AccountManager(
    UserManager<ScoutzoUser> users,
    SignInManager<ScoutzoUser> signIn,
    AccountEmails emails,
    IMarkets markets,
    TimeProvider time,
    ILogger<AccountManager> logger)
{
    public const int MaxDisplayName = 64;
    public const int MaxNamePart = 50;
    public const int MaxEmail = 256;

    /// <summary>Creates the account and signs in. The account works straight away; a confirmation email follows.</summary>
    public async Task<AccountResult<MeResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var firstName = RequiredName(request.FirstName, "firstName", "first name", errors);
        var lastName = RequiredName(request.LastName, "lastName", "last name", errors);

        var email = request.Email?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            errors["email"] = ["Enter your email address."];
        }
        else if (!IsEmailAddress(email))
        {
            errors["email"] = ["Enter a valid email address, like name@example.com."];
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors["password"] = ["Enter a password."];
        }

        if (errors.Count > 0)
        {
            return AccountResult<MeResponse>.Invalid(errors);
        }

        var user = new ScoutzoUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            DisplayName = firstName,
            CreatedAt = time.GetUtcNow(),
        };
        var result = await users.CreateAsync(user, request.Password!);
        if (!result.Succeeded)
        {
            return AccountResult<MeResponse>.Invalid(ToFieldErrors(result.Errors));
        }

        await signIn.SignInAsync(user, isPersistent: true);

        // A failed email never fails sign-up (the user can resend it).
        try
        {
            await emails.SendVerificationAsync(user, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Couldn't send the confirmation email after sign-up");
        }

        return AccountResult<MeResponse>.Ok(ToResponse(user));
    }

    public async Task<AccountResult<MeResponse>> LoginAsync(LoginRequest request)
    {
        var user = string.IsNullOrWhiteSpace(request.Email) ? null : await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || string.IsNullOrEmpty(request.Password))
        {
            return AccountResult<MeResponse>.Fail(AccountOutcome.InvalidCredentials);
        }

        var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        return result.IsLockedOut ? AccountResult<MeResponse>.Fail(AccountOutcome.LockedOut)
            : result.Succeeded ? AccountResult<MeResponse>.Ok(ToResponse(user))
            : AccountResult<MeResponse>.Fail(AccountOutcome.InvalidCredentials);
    }

    public Task LogoutAsync() => signIn.SignOutAsync();

    public async Task<MeResponse?> GetMeAsync(Guid userId) =>
        await users.FindByIdAsync(userId.ToString()) is { } user ? ToResponse(user) : null;

    public async Task<AccountResult<MeResponse>> UpdateMeAsync(Guid userId, UpdateMeRequest request)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return AccountResult<MeResponse>.Fail(AccountOutcome.Unauthorized);
        }

        var errors = new Dictionary<string, string[]>();
        if (request.DisplayName is not null)
        {
            var name = request.DisplayName.Trim();
            if (name.Length is 0 or > MaxDisplayName)
            {
                errors["displayName"] = [$"Display name must be 1 to {MaxDisplayName} characters."];
            }
            else
            {
                user.DisplayName = name;
            }
        }

        if (request.Country is not null && markets.ValidateCountry(request.Country, errors) is { } country)
        {
            user.Country = country;
        }

        if (errors.Count > 0)
        {
            return AccountResult<MeResponse>.Invalid(errors);
        }

        await users.UpdateAsync(user);
        return AccountResult<MeResponse>.Ok(ToResponse(user));
    }

    /// <summary>Confirms an email with the token from its link. Confirming twice is fine.</summary>
    public async Task<AccountOutcome> VerifyEmailAsync(VerifyEmailRequest request)
    {
        var token = AccountEmails.DecodeToken(request.Token);
        var user = request.UserId is { } id && token is not null ? await users.FindByIdAsync(id.ToString()) : null;
        if (user is null || token is null)
        {
            return AccountOutcome.InvalidLink;
        }

        if (user.EmailConfirmed)
        {
            return AccountOutcome.Ok;
        }

        return (await users.ConfirmEmailAsync(user, token)).Succeeded ? AccountOutcome.Ok : AccountOutcome.InvalidLink;
    }

    /// <summary>
    /// Emails a reset link if an account uses the address. Sent even before the address is confirmed: only that inbox can
    /// use the link, and resetting through it proves the address. Callers answer the same either way.
    /// </summary>
    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim();
        if (!string.IsNullOrEmpty(email) && email.Length <= MaxEmail && await users.FindByEmailAsync(email) is { } user)
        {
            await emails.SendPasswordResetAsync(user, cancellationToken);
        }
    }

    /// <summary>Sets a new password from a reset link; confirms the email and clears any lockout.</summary>
    public async Task<AccountResult<bool>> ResetPasswordAsync(ResetPasswordRequest request)
    {
        var token = AccountEmails.DecodeToken(request.Token);
        var user = request.UserId is { } id && token is not null ? await users.FindByIdAsync(id.ToString()) : null;
        if (user is null || token is null)
        {
            return AccountResult<bool>.Fail(AccountOutcome.InvalidLink);
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            return AccountResult<bool>.Invalid(new Dictionary<string, string[]> { ["password"] = ["Enter a new password."] });
        }

        var result = await users.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
                ? AccountResult<bool>.Fail(AccountOutcome.InvalidLink)
                : AccountResult<bool>.Invalid(ToFieldErrors(result.Errors));
        }

        // The link reached this inbox, so the address is confirmed; and a forgotten password shouldn't stay locked out.
        user.EmailConfirmed = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        await users.UpdateAsync(user);
        return AccountResult<bool>.Ok(true);
    }

    /// <summary>Sends the confirmation email again (at most once a minute, see <see cref="AccountEmails"/>).</summary>
    public async Task<AccountOutcome> ResendVerificationAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return AccountOutcome.Unauthorized;
        }

        if (user.EmailConfirmed)
        {
            return AccountOutcome.AlreadyDone;
        }

        await emails.SendVerificationAsync(user, cancellationToken);
        return AccountOutcome.Ok;
    }

    /// <summary>A trimmed, required name part (1–50 characters, no control characters), or null with an error added.</summary>
    private static string? RequiredName(string? value, string field, string label, Dictionary<string, string[]> errors)
    {
        var name = value?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            errors[field] = [$"Enter your {label}."];
            return null;
        }

        if (name.Length > MaxNamePart)
        {
            errors[field] = [$"Your {label} can be at most {MaxNamePart} characters."];
            return null;
        }

        if (name.Any(char.IsControl))
        {
            errors[field] = [$"Your {label} contains characters we can't use."];
            return null;
        }

        return name;
    }

    /// <summary>One plain address (no display name, no list) with a dot in the domain.</summary>
    private static bool IsEmailAddress(string email) =>
        email.Length <= MaxEmail
        && System.Net.Mail.MailAddress.TryCreate(email, out var address)
        && address.Address == email
        && address.Host.Contains('.', StringComparison.Ordinal)
        && !address.Host.StartsWith('.')
        && !address.Host.EndsWith('.');

    /// <summary>Groups Identity errors by the form field they belong to.</summary>
    private static Dictionary<string, string[]> ToFieldErrors(IEnumerable<IdentityError> errors) =>
        errors
            .Select(e => e.Code switch
            {
                "DuplicateEmail" or "DuplicateUserName" => ("email", "An account with this email already exists."),
                _ when e.Code.StartsWith("Password", StringComparison.Ordinal) => ("password", e.Description),
                _ when e.Code.Contains("Email", StringComparison.Ordinal) || e.Code.Contains("UserName", StringComparison.Ordinal) => ("email", e.Description),
                _ => ("account", e.Description),
            })
            .GroupBy(e => e.Item1)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Item2).Distinct().ToArray());

    private static MeResponse ToResponse(ScoutzoUser user) =>
        new(user.Id, user.DisplayName ?? user.Email ?? "", user.FirstName, user.LastName, user.Email ?? "", user.EmailConfirmed, user.Country, user.CreatedAt);
}
