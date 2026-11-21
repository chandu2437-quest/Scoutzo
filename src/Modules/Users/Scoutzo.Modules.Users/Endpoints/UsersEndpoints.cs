using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Users.Application;
using Scoutzo.Modules.Users.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Users.Endpoints;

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

internal static class UsersEndpoints
{
    public const int MaxDisplayName = 64;
    public const int MaxNamePart = 50;
    public const int MaxEmail = 256;

    public static IEndpointRouteBuilder MapUsersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/api/auth").WithTags("Auth").RequireRateLimiting(RateLimitPolicies.Auth);

        auth.MapPost("/register", Register)
            .WithName("Auth_Register")
            .WithSummary("Creates an account and signs in (sets the HTTP-only auth cookie).")
            .WithDescription("First name, last name, email and password are required; password at least 8 characters with an uppercase letter, a number and a special character. Requires the X-Scoutzo-Csrf header.");

        auth.MapPost("/login", Login)
            .WithName("Auth_Login")
            .WithSummary("Signs in with email and password (sets the HTTP-only auth cookie).")
            .WithDescription("401 for a wrong email or password; 423 while the account is locked after repeated failures.");

        auth.MapPost("/logout", Logout)
            .WithName("Auth_Logout")
            .WithSummary("Signs out (clears the auth cookie).");

        auth.MapPost("/verify-email", VerifyEmail)
            .WithName("Auth_VerifyEmail")
            .WithSummary("Confirms an email address with the token from the confirmation email. Works signed in or out.")
            .WithDescription("204 when confirmed (or already confirmed); 400 when the link is invalid or expired.");

        auth.MapPost("/forgot-password", ForgotPassword)
            .WithName("Auth_ForgotPassword")
            .WithSummary("Emails a password-reset link if an account uses this address.")
            .WithDescription("Always 202, whether or not the account exists, so the answer doesn't reveal who has an account.");

        auth.MapPost("/reset-password", ResetPassword)
            .WithName("Auth_ResetPassword")
            .WithSummary("Sets a new password with the token from the reset email. Signs out other sessions.")
            .WithDescription("204 on success; 400 for a weak password or an invalid, used or expired link.");

        var me = endpoints.MapGroup("/api/users").WithTags("Users").RequireAuthorization();

        me.MapGet("/me", GetMe)
            .WithName("Users_GetMe")
            .WithSummary("The signed-in user's profile. 401 when not signed in.");

        me.MapPatch("/me", UpdateMe)
            .WithName("Users_UpdateMe")
            .WithSummary("Updates the signed-in user's display name or country.");

        me.MapPost("/me/verification-email", ResendVerification)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithName("Users_ResendVerificationEmail")
            .WithSummary("Sends the confirmation email again (at most once a minute). 204 if the email is already confirmed.");

        return endpoints;
    }

    private static async Task<Results<Created<MeResponse>, ValidationProblem>> Register(
        RegisterRequest request, UserManager<ScoutzoUser> users, SignInManager<ScoutzoUser> signIn, TimeProvider time,
        AccountEmails emails, ILoggerFactory loggers, CancellationToken cancellationToken)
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
            return TypedResults.ValidationProblem(errors);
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
            return TypedResults.ValidationProblem(ToFieldErrors(result.Errors));
        }

        await signIn.SignInAsync(user, isPersistent: true);

        // The account works right away; a failed email never fails sign-up (the user can resend it).
        try
        {
            await emails.SendVerificationAsync(user, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            loggers.CreateLogger(typeof(UsersEndpoints)).LogError(ex, "Couldn't send the confirmation email after sign-up");
        }

        return TypedResults.Created("/api/users/me", ToResponse(user));
    }

    private static async Task<Results<Ok<MeResponse>, ProblemHttpResult>> Login(
        LoginRequest request, UserManager<ScoutzoUser> users, SignInManager<ScoutzoUser> signIn)
    {
        var user = string.IsNullOrWhiteSpace(request.Email) ? null : await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || string.IsNullOrEmpty(request.Password))
        {
            return InvalidCredentials();
        }

        var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return TypedResults.Problem(
                title: "Account temporarily locked",
                detail: "Too many failed sign-in attempts. Try again in 15 minutes.",
                statusCode: StatusCodes.Status423Locked);
        }

        return result.Succeeded ? TypedResults.Ok(ToResponse(user)) : InvalidCredentials();
    }

    private static async Task<NoContent> Logout(SignInManager<ScoutzoUser> signIn)
    {
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> VerifyEmail(VerifyEmailRequest request, UserManager<ScoutzoUser> users)
    {
        var token = AccountEmails.DecodeToken(request.Token);
        var user = request.UserId is { } id && token is not null ? await users.FindByIdAsync(id.ToString()) : null;
        if (user is null || token is null)
        {
            return InvalidLink();
        }

        if (user.EmailConfirmed)
        {
            return TypedResults.NoContent();
        }

        return (await users.ConfirmEmailAsync(user, token)).Succeeded ? TypedResults.NoContent() : InvalidLink();
    }

    private static async Task<Accepted> ForgotPassword(
        ForgotPasswordRequest request, UserManager<ScoutzoUser> users, AccountEmails emails, CancellationToken cancellationToken)
    {
        // Sent to the account's address even before it is confirmed: only that inbox can use the link,
        // and resetting through it proves the address (see ResetPassword).
        var email = request.Email?.Trim();
        if (!string.IsNullOrEmpty(email) && email.Length <= 256 && await users.FindByEmailAsync(email) is { } user)
        {
            await emails.SendPasswordResetAsync(user, cancellationToken);
        }

        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> ResetPassword(
        ResetPasswordRequest request, UserManager<ScoutzoUser> users)
    {
        var token = AccountEmails.DecodeToken(request.Token);
        var user = request.UserId is { } id && token is not null ? await users.FindByIdAsync(id.ToString()) : null;
        if (user is null || token is null)
        {
            return InvalidLink();
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["Enter a new password."] });
        }

        var result = await users.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
                ? InvalidLink()
                : TypedResults.ValidationProblem(ToFieldErrors(result.Errors));
        }

        // The link reached this inbox, so the address is confirmed; and a forgotten password shouldn't stay locked out.
        user.EmailConfirmed = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        await users.UpdateAsync(user);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Accepted, NoContent, UnauthorizedHttpResult>> ResendVerification(
        ICurrentUser current, UserManager<ScoutzoUser> users, AccountEmails emails, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(current.RequiredUserId.ToString()) is not { } user)
        {
            return TypedResults.Unauthorized();
        }

        if (user.EmailConfirmed)
        {
            return TypedResults.NoContent();
        }

        await emails.SendVerificationAsync(user, cancellationToken);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> GetMe(ICurrentUser current, UserManager<ScoutzoUser> users) =>
        await users.FindByIdAsync(current.RequiredUserId.ToString()) is { } user
            ? TypedResults.Ok(ToResponse(user))
            : TypedResults.Unauthorized();

    private static async Task<Results<Ok<MeResponse>, ValidationProblem, UnauthorizedHttpResult>> UpdateMe(
        UpdateMeRequest request, ICurrentUser current, UserManager<ScoutzoUser> users, IMarkets markets)
    {
        var user = await users.FindByIdAsync(current.RequiredUserId.ToString());
        if (user is null)
        {
            return TypedResults.Unauthorized();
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
            return TypedResults.ValidationProblem(errors);
        }

        await users.UpdateAsync(user);
        return TypedResults.Ok(ToResponse(user));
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

    private static ProblemHttpResult InvalidLink() =>
        TypedResults.Problem(
            title: "This link is invalid or has expired",
            detail: "Request a new email and use the latest link.",
            statusCode: StatusCodes.Status400BadRequest);

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem(title: "Incorrect email or password", statusCode: StatusCodes.Status401Unauthorized);

    private static MeResponse ToResponse(ScoutzoUser user) =>
        new(user.Id, user.DisplayName ?? user.Email ?? "", user.FirstName, user.LastName, user.Email ?? "", user.EmailConfirmed, user.Country, user.CreatedAt);
}
