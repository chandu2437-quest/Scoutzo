using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Users.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;

namespace Scoutzo.Modules.Users.Endpoints;

public sealed record RegisterRequest(string? Email, string? Password, string? DisplayName);

public sealed record LoginRequest(string? Email, string? Password);

/// <summary>Only the fields to change; null leaves a field as it is.</summary>
public sealed record UpdateMeRequest(string? DisplayName, string? Country);

public sealed record MeResponse(Guid Id, string DisplayName, string Email, string? Country, DateTimeOffset CreatedAt);

internal static class UsersEndpoints
{
    public const int MaxDisplayName = 64;

    public static IEndpointRouteBuilder MapUsersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/api/auth").WithTags("Auth").RequireRateLimiting(RateLimitPolicies.Auth);

        auth.MapPost("/register", Register)
            .WithName("Auth_Register")
            .WithSummary("Creates an account and signs in (sets the HTTP-only auth cookie).")
            .WithDescription("Password: at least 10 characters. Requires the X-Scoutzo-Csrf header.");

        auth.MapPost("/login", Login)
            .WithName("Auth_Login")
            .WithSummary("Signs in with email and password (sets the HTTP-only auth cookie).")
            .WithDescription("401 for a wrong email or password; 423 while the account is locked after repeated failures.");

        auth.MapPost("/logout", Logout)
            .WithName("Auth_Logout")
            .WithSummary("Signs out (clears the auth cookie).");

        var me = endpoints.MapGroup("/api/users").WithTags("Users").RequireAuthorization();

        me.MapGet("/me", GetMe)
            .WithName("Users_GetMe")
            .WithSummary("The signed-in user's profile. 401 when not signed in.");

        me.MapPatch("/me", UpdateMe)
            .WithName("Users_UpdateMe")
            .WithSummary("Updates the signed-in user's display name or country.");

        return endpoints;
    }

    private static async Task<Results<Created<MeResponse>, ValidationProblem>> Register(
        RegisterRequest request, UserManager<ScoutzoUser> users, SignInManager<ScoutzoUser> signIn, TimeProvider time)
    {
        var errors = new Dictionary<string, string[]>();
        var email = request.Email?.Trim();
        if (string.IsNullOrEmpty(email) || !email.Contains('@'))
        {
            errors["email"] = ["Enter a valid email address."];
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors["password"] = ["Enter a password."];
        }

        var displayName = request.DisplayName?.Trim();
        if (displayName is { Length: > MaxDisplayName })
        {
            errors["displayName"] = [$"Display name can be at most {MaxDisplayName} characters."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var user = new ScoutzoUser
        {
            UserName = email,
            Email = email,
            DisplayName = string.IsNullOrEmpty(displayName) ? email!.Split('@')[0] : displayName,
            CreatedAt = time.GetUtcNow(),
        };
        var result = await users.CreateAsync(user, request.Password!);
        if (!result.Succeeded)
        {
            return TypedResults.ValidationProblem(ToFieldErrors(result.Errors));
        }

        await signIn.SignInAsync(user, isPersistent: true);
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

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem(title: "Incorrect email or password", statusCode: StatusCodes.Status401Unauthorized);

    private static MeResponse ToResponse(ScoutzoUser user) =>
        new(user.Id, user.DisplayName ?? user.Email ?? "", user.Email ?? "", user.Country, user.CreatedAt);
}
