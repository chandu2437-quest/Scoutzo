using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.Managers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Users.Endpoints.Dtos;
using Scoutzo.Modules.Users.Endpoints.Mappings;

namespace Scoutzo.Modules.Users.Endpoints;

internal static class UsersEndpoints
{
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

    private static async Task<Results<Created<MeResponseDto>, ValidationProblem>> Register(
        RegisterRequestDto request, AccountManager accounts, CancellationToken cancellationToken)
    {
        var result = await accounts.RegisterAsync(request.ToModel(), cancellationToken);
        return result.Outcome == AccountOutcome.Ok
            ? TypedResults.Created("/api/users/me", result.Value!.ToDto())
            : TypedResults.ValidationProblem(result.Errors!);
    }

    private static async Task<Results<Ok<MeResponseDto>, ProblemHttpResult>> Login(LoginRequestDto request, AccountManager accounts)
    {
        var result = await accounts.LoginAsync(request.ToModel());
        return result.Outcome switch
        {
            AccountOutcome.Ok => TypedResults.Ok(result.Value!.ToDto()),
            AccountOutcome.LockedOut => TypedResults.Problem(
                title: "Account temporarily locked",
                detail: "Too many failed sign-in attempts. Try again in 15 minutes.",
                statusCode: StatusCodes.Status423Locked),
            _ => InvalidCredentials(),
        };
    }

    private static async Task<NoContent> Logout(AccountManager accounts)
    {
        await accounts.LogoutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> VerifyEmail(VerifyEmailRequestDto request, AccountManager accounts) =>
        await accounts.VerifyEmailAsync(request.ToModel()) == AccountOutcome.Ok ? TypedResults.NoContent() : InvalidLink();

    private static async Task<Accepted> ForgotPassword(ForgotPasswordRequestDto request, AccountManager accounts, CancellationToken cancellationToken)
    {
        await accounts.ForgotPasswordAsync(request.ToModel(), cancellationToken);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> ResetPassword(ResetPasswordRequestDto request, AccountManager accounts)
    {
        var result = await accounts.ResetPasswordAsync(request.ToModel());
        return result.Outcome switch
        {
            AccountOutcome.Ok => TypedResults.NoContent(),
            AccountOutcome.Invalid => TypedResults.ValidationProblem(result.Errors!),
            _ => InvalidLink(),
        };
    }

    private static async Task<Results<Accepted, NoContent, UnauthorizedHttpResult>> ResendVerification(
        ICurrentUser current, AccountManager accounts, CancellationToken cancellationToken) =>
        await accounts.ResendVerificationAsync(current.RequiredUserId, cancellationToken) switch
        {
            AccountOutcome.Ok => TypedResults.Accepted((string?)null),
            AccountOutcome.AlreadyDone => TypedResults.NoContent(),
            _ => TypedResults.Unauthorized(),
        };

    private static async Task<Results<Ok<MeResponseDto>, UnauthorizedHttpResult>> GetMe(ICurrentUser current, AccountManager accounts) =>
        await accounts.GetMeAsync(current.RequiredUserId) is { } me ? TypedResults.Ok(me.ToDto()) : TypedResults.Unauthorized();

    private static async Task<Results<Ok<MeResponseDto>, ValidationProblem, UnauthorizedHttpResult>> UpdateMe(
        UpdateMeRequestDto request, ICurrentUser current, AccountManager accounts)
    {
        var result = await accounts.UpdateMeAsync(current.RequiredUserId, request.ToModel());
        return result.Outcome switch
        {
            AccountOutcome.Ok => TypedResults.Ok(result.Value!.ToDto()),
            AccountOutcome.Invalid => TypedResults.ValidationProblem(result.Errors!),
            _ => TypedResults.Unauthorized(),
        };
    }

    private static ProblemHttpResult InvalidLink() =>
        TypedResults.Problem(
            title: "This link is invalid or has expired",
            detail: "Request a new email and use the latest link.",
            statusCode: StatusCodes.Status400BadRequest);

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem(title: "Incorrect email or password", statusCode: StatusCodes.Status401Unauthorized);
}
